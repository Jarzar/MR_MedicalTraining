import math
import threading
import time

import cv2
import mediapipe as mp
from flask import Flask, jsonify
from mediapipe.tasks import python
from mediapipe.tasks.python import vision


CAMERA_INDEX = 0
SERVER_PORT = 5001
MODEL_PATH = "hand_landmarker.task"

# True untuk webcam laptop seperti tampilan cermin.
# Nanti dapat diubah menjadi False saat memakai kamera Moverio.
MIRROR_INPUT = True

PINCH_THRESHOLD = 0.40

app = Flask(__name__)
state_lock = threading.Lock()

latest_result = {
    "handDetected": False,
    "handedness": "",
    "indexTip": {"x": 0.5, "y": 0.5, "z": 0.0},
    "thumbTip": {"x": 0.5, "y": 0.5, "z": 0.0},
    "pinching": False,
    "pinchRatio": 999.0,
    "confidence": 0.0,
    "timestamp": 0
}


def distance(a, b):
    return math.sqrt(
        (a.x - b.x) ** 2 +
        (a.y - b.y) ** 2 +
        (a.z - b.z) ** 2
    )


def update_no_hand():
    global latest_result

    with state_lock:
        latest_result = {
            "handDetected": False,
            "handedness": "",
            "indexTip": {"x": 0.5, "y": 0.5, "z": 0.0},
            "thumbTip": {"x": 0.5, "y": 0.5, "z": 0.0},
            "pinching": False,
            "pinchRatio": 999.0,
            "confidence": 0.0,
            "timestamp": int(time.time() * 1000)
        }


def camera_loop():
    global latest_result

    base_options = python.BaseOptions(model_asset_path=MODEL_PATH)

    options = vision.HandLandmarkerOptions(
        base_options=base_options,
        running_mode=vision.RunningMode.VIDEO,
        num_hands=1,
        min_hand_detection_confidence=0.5,
        min_hand_presence_confidence=0.5,
        min_tracking_confidence=0.5
    )

    camera = cv2.VideoCapture(CAMERA_INDEX)

    if not camera.isOpened():
        print("ERROR: Webcam tidak dapat dibuka.")
        return

    camera.set(cv2.CAP_PROP_FRAME_WIDTH, 640)
    camera.set(cv2.CAP_PROP_FRAME_HEIGHT, 480)

    start_time = time.monotonic()

    with vision.HandLandmarker.create_from_options(options) as landmarker:
        while True:
            success, frame = camera.read()

            if not success:
                update_no_hand()
                continue

            if MIRROR_INPUT:
                frame = cv2.flip(frame, 1)

            rgb_frame = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)

            mp_image = mp.Image(
                image_format=mp.ImageFormat.SRGB,
                data=rgb_frame
            )

            timestamp_ms = int(
                (time.monotonic() - start_time) * 1000
            )

            result = landmarker.detect_for_video(
                mp_image,
                timestamp_ms
            )

            if result.hand_landmarks:
                landmarks = result.hand_landmarks[0]

                wrist = landmarks[0]
                thumb_tip = landmarks[4]
                index_tip = landmarks[8]
                middle_mcp = landmarks[9]

                pinch_distance = distance(thumb_tip, index_tip)
                hand_size = max(distance(wrist, middle_mcp), 0.0001)
                pinch_ratio = pinch_distance / hand_size
                pinching = pinch_ratio < PINCH_THRESHOLD

                handedness = ""
                confidence = 0.0

                if result.handedness:
                    category = result.handedness[0][0]
                    handedness = category.category_name
                    confidence = category.score

                with state_lock:
                    latest_result = {
                        "handDetected": True,
                        "handedness": handedness,
                        "indexTip": {
                            "x": index_tip.x,
                            "y": index_tip.y,
                            "z": index_tip.z
                        },
                        "thumbTip": {
                            "x": thumb_tip.x,
                            "y": thumb_tip.y,
                            "z": thumb_tip.z
                        },
                        "pinching": pinching,
                        "pinchRatio": pinch_ratio,
                        "confidence": confidence,
                        "timestamp": int(time.time() * 1000)
                    }

                for landmark in landmarks:
                    px = int(landmark.x * frame.shape[1])
                    py = int(landmark.y * frame.shape[0])

                    cv2.circle(
                        frame,
                        (px, py),
                        4,
                        (0, 255, 255),
                        -1
                    )

                status_text = "PINCH" if pinching else "OPEN"

                cv2.putText(
                    frame,
                    status_text,
                    (20, 40),
                    cv2.FONT_HERSHEY_SIMPLEX,
                    1,
                    (0, 255, 0) if pinching else (255, 255, 255),
                    2
                )

                cv2.putText(
                    frame,
                    f"Pinch ratio: {pinch_ratio:.2f}",
                    (20, 75),
                    cv2.FONT_HERSHEY_SIMPLEX,
                    0.7,
                    (255, 255, 255),
                    2
                )

            else:
                update_no_hand()

            cv2.imshow("MediaPipe Hand Tracking", frame)

            if cv2.waitKey(1) & 0xFF == ord("q"):
                break

    camera.release()
    cv2.destroyAllWindows()


@app.get("/hand")
def get_hand():
    with state_lock:
        return jsonify(latest_result)


@app.get("/health")
def health():
    return jsonify({
        "status": "ok",
        "service": "hand-tracking"
    })


if __name__ == "__main__":
    camera_thread = threading.Thread(
        target=camera_loop,
        daemon=True
    )

    camera_thread.start()

    app.run(
        host="0.0.0.0",
        port=SERVER_PORT,
        debug=False,
        use_reloader=False
    )