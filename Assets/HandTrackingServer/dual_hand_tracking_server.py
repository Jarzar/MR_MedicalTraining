import copy
import math
import threading
import time
from pathlib import Path

import cv2
import mediapipe as mp
from flask import Flask, jsonify
from mediapipe.tasks import python
from mediapipe.tasks.python import vision


# =========================================================
# KONFIGURASI
# =========================================================

CAMERA_INDEX = 0
SERVER_PORT = 5001

# True membuat tampilan seperti kaca/cermin.
MIRROR_INPUT = True

# Gunakan True jika label Left dan Right masih tertukar.
SWAP_HANDEDNESS = True

# Pinch baru aktif ketika ibu jari dan telunjuk benar-benar dekat.
PINCH_THRESHOLD = 0.30

# Status pinch dilepas tanpa harus membuka tangan terlalu lebar.
# Nilainya harus lebih besar daripada PINCH_THRESHOLD.
PINCH_RELEASE_THRESHOLD = 0.42

# Kondisi harus stabil selama beberapa frame agar tidak false positive.
PINCH_CONFIRM_FRAMES = 3
PINCH_RELEASE_FRAMES = 3

MODEL_PATH = Path(__file__).with_name(
    "hand_landmarker.task"
)

SERVER_VERSION = "3.0-dual-hand"


# =========================================================
# FLASK DAN DATA
# =========================================================

app = Flask(__name__)
data_lock = threading.Lock()

latest_dual_result = {
    "timestamp": 0,
    "hands": [],
    "detected": False,
    "hand_detected": False,
    "handDetected": False,
    "indexTip": {
        "x": 0.5,
        "y": 0.5,
        "z": 0.0
    },
    "x": 0.5,
    "y": 0.5,
    "index_x": 0.5,
    "index_y": 0.5,
    "pinch": False,
    "is_pinching": False,
    "isPinching": False
}

# Menyimpan status pinch agar tidak berkedip.
pinch_states = {
    "Left": False,
    "Right": False,
    "Unknown": False
}

pinch_close_counts = {
    "Left": 0,
    "Right": 0,
    "Unknown": 0
}

pinch_open_counts = {
    "Left": 0,
    "Right": 0,
    "Unknown": 0
}


# =========================================================
# KONEKSI LANDMARK MEDIAPIPE
# =========================================================

CONNECTIONS = [
    (0, 1), (1, 2), (2, 3), (3, 4),

    (0, 5), (5, 6), (6, 7), (7, 8),

    (5, 9), (9, 10), (10, 11), (11, 12),

    (9, 13), (13, 14), (14, 15), (15, 16),

    (13, 17), (17, 18), (18, 19), (19, 20),

    (0, 17)
]


# =========================================================
# UTILITAS
# =========================================================

def distance_2d(point_a, point_b):
    return math.sqrt(
        (point_a.x - point_b.x) ** 2
        + (point_a.y - point_b.y) ** 2
    )


def correct_handedness(handedness):
    if not SWAP_HANDEDNESS:
        return handedness

    if handedness == "Left":
        return "Right"

    if handedness == "Right":
        return "Left"

    return handedness


def get_handedness(result, index):
    if index >= len(result.handedness):
        return "Unknown", 0.0

    if len(result.handedness[index]) == 0:
        return "Unknown", 0.0

    category = result.handedness[index][0]

    handedness = correct_handedness(
        category.category_name
    )

    confidence = float(category.score)

    return handedness, confidence


def calculate_pinch(landmarks, handedness):
    """
    Menghitung pinch menggunakan koordinat 2D.

    Landmark:
    0 = pergelangan tangan
    4 = ujung ibu jari
    8 = ujung telunjuk
    9 = pangkal jari tengah
    """

    if landmarks is None or len(landmarks) < 21:
        pinch_states[handedness] = False
        pinch_close_counts[handedness] = 0
        pinch_open_counts[handedness] = 0
        return False, 999.0

    thumb_tip = landmarks[4]
    index_tip = landmarks[8]

    wrist = landmarks[0]
    middle_finger_base = landmarks[9]

    pinch_distance = distance_2d(
        thumb_tip,
        index_tip
    )

    palm_length = distance_2d(
        wrist,
        middle_finger_base
    )

    if palm_length <= 0.0001:
        pinch_states[handedness] = False
        pinch_close_counts[handedness] = 0
        pinch_open_counts[handedness] = 0
        return False, 999.0

    pinch_ratio = pinch_distance / palm_length

    previous_state = pinch_states.get(
        handedness,
        False
    )

    if previous_state:
        pinch_close_counts[handedness] = 0

        if pinch_ratio >= PINCH_RELEASE_THRESHOLD:
            pinch_open_counts[handedness] = (
                pinch_open_counts.get(handedness, 0) + 1
            )
        else:
            pinch_open_counts[handedness] = 0

        is_pinching = not (
            pinch_open_counts[handedness]
            >= PINCH_RELEASE_FRAMES
        )

        if not is_pinching:
            pinch_open_counts[handedness] = 0
    else:
        pinch_open_counts[handedness] = 0

        if pinch_ratio <= PINCH_THRESHOLD:
            pinch_close_counts[handedness] = (
                pinch_close_counts.get(handedness, 0) + 1
            )
        else:
            pinch_close_counts[handedness] = 0

        is_pinching = (
            pinch_close_counts[handedness]
            >= PINCH_CONFIRM_FRAMES
        )

        if is_pinching:
            pinch_close_counts[handedness] = 0

    pinch_states[handedness] = is_pinching

    return is_pinching, pinch_ratio


def landmark_to_dict(landmark):
    return {
        "x": float(landmark.x),
        "y": float(landmark.y),
        "z": float(landmark.z)
    }


# =========================================================
# VISUALISASI OPENCV
# =========================================================

def draw_hand(
    frame,
    landmarks,
    handedness,
    pinch,
    pinch_ratio
):
    height, width, _ = frame.shape

    if handedness == "Left":
        color = (255, 180, 0)
    elif handedness == "Right":
        color = (0, 255, 120)
    else:
        color = (255, 255, 255)

    points = []

    for landmark in landmarks:
        x = int(landmark.x * width)
        y = int(landmark.y * height)

        points.append((x, y))

    for start_index, end_index in CONNECTIONS:
        cv2.line(
            frame,
            points[start_index],
            points[end_index],
            color,
            2
        )

    for index, point in enumerate(points):
        point_color = color
        point_radius = 4

        # Ujung ibu jari dan telunjuk diperbesar.
        if index in (4, 8):
            point_color = (0, 0, 255)
            point_radius = 7

        cv2.circle(
            frame,
            point,
            point_radius,
            point_color,
            -1
        )

    wrist_x, wrist_y = points[0]

    if pinch:
        status = f"PINCH {pinch_ratio:.2f}"
        status_color = (0, 255, 255)
    else:
        status = f"OPEN {pinch_ratio:.2f}"
        status_color = color

    cv2.putText(
        frame,
        f"{handedness} - {status}",
        (wrist_x, max(35, wrist_y - 20)),
        cv2.FONT_HERSHEY_SIMPLEX,
        0.6,
        status_color,
        2
    )


# =========================================================
# ENDPOINT FLASK
# =========================================================

@app.route("/health")
def health():
    return jsonify({
        "status": "ok",
        "mode": "dual_hand",
        "version": SERVER_VERSION,
        "mirrorInput": MIRROR_INPUT,
        "swapHandedness": SWAP_HANDEDNESS,
        "pinchThreshold": PINCH_THRESHOLD,
        "pinchReleaseThreshold":
            PINCH_RELEASE_THRESHOLD
    })


@app.route("/hands")
def hands():
    with data_lock:
        return jsonify(
            copy.deepcopy(latest_dual_result)
        )


def run_flask():
    app.run(
        host="127.0.0.1",
        port=SERVER_PORT,
        threaded=True,
        use_reloader=False
    )


# =========================================================
# PEMROSESAN HASIL MEDIAPIPE
# =========================================================

def update_results(result, timestamp):
    global latest_dual_result

    hands_output = []
    display_output = []
    detected_handedness = set()

    if result.hand_landmarks:
        for index, normalized_landmarks in enumerate(
            result.hand_landmarks
        ):
            handedness, handedness_score = (
                get_handedness(result, index)
            )

            detected_handedness.add(handedness)

            world_landmarks = []

            if index < len(result.hand_world_landmarks):
                world_landmarks = (
                    result.hand_world_landmarks[index]
                )

            pinch, pinch_ratio = calculate_pinch(
                normalized_landmarks,
                handedness
            )

            hand_output = {
                "handedness": handedness,
                "score": handedness_score,
                "pinch": pinch,
                "pinchRatio": float(pinch_ratio),

                "landmarks": [
                    landmark_to_dict(item)
                    for item in normalized_landmarks
                ],

                "worldLandmarks": [
                    landmark_to_dict(item)
                    for item in world_landmarks
                ]
            }

            hands_output.append(hand_output)

            display_output.append({
                "landmarks": normalized_landmarks,
                "handedness": handedness,
                "pinch": pinch,
                "pinchRatio": pinch_ratio
            })

    # Reset status pinch tangan yang sudah tidak terlihat.
    for label in list(pinch_states.keys()):
        if label not in detected_handedness:
            pinch_states[label] = False
            pinch_close_counts[label] = 0
            pinch_open_counts[label] = 0

    # =====================================================
    # DATA UI SATU CURSOR, DIGABUNGKAN KE ENDPOINT /hands
    # =====================================================

    legacy_hand = None

    # Tangan kanan diprioritaskan sebagai HandCursor lama.
    for hand in hands_output:
        if hand["handedness"].lower() == "right":
            legacy_hand = hand
            break

    if legacy_hand is None and len(hands_output) > 0:
        legacy_hand = hands_output[0]

    if legacy_hand is not None:
        index_tip = legacy_hand["landmarks"][8]

        index_x = index_tip["x"]
        index_y = index_tip["y"]
        pinch_value = legacy_hand["pinch"]

        legacy_output = {
            # Status tangan
            "detected": True,
            "handDetected": True,
            "hand_detected": True,
            "isHandDetected": True,
            "is_hand_detected": True,

            # Struktur yang dibaca oleh HandTrackingResult.indexTip
            # pada MediaPipeHandClient.cs.
            "indexTip": {
                "x": index_tip["x"],
                "y": index_tip["y"],
                "z": index_tip["z"]
            },

            # Koordinat versi sederhana
            "x": index_x,
            "y": index_y,

            # Variasi nama koordinat telunjuk
            "indexX": index_x,
            "indexY": index_y,
            "index_x": index_x,
            "index_y": index_y,

            "indexTipX": index_x,
            "indexTipY": index_y,
            "index_tip_x": index_x,
            "index_tip_y": index_y,

            # Variasi nama status pinch
            "pinch": pinch_value,
            "pinching": pinch_value,
            "isPinching": pinch_value,
            "is_pinching": pinch_value
        }

    else:
        legacy_output = {
            "detected": False,
            "handDetected": False,
            "hand_detected": False,
            "isHandDetected": False,
            "is_hand_detected": False,

            # Pertahankan struktur JSON yang sama meskipun tangan
            # sedang tidak terdeteksi.
            "indexTip": {
                "x": 0.5,
                "y": 0.5,
                "z": 0.0
            },

            "x": 0.5,
            "y": 0.5,

            "indexX": 0.5,
            "indexY": 0.5,
            "index_x": 0.5,
            "index_y": 0.5,

            "indexTipX": 0.5,
            "indexTipY": 0.5,
            "index_tip_x": 0.5,
            "index_tip_y": 0.5,

            "pinch": False,
            "pinching": False,
            "isPinching": False,
            "is_pinching": False
        }

    with data_lock:
        latest_dual_result = {
            "timestamp": timestamp,
            "hands": hands_output,
            **legacy_output
        }

    return display_output


# =========================================================
# TRACKING LOOP
# =========================================================

def tracking_loop():
    if not MODEL_PATH.exists():
        raise FileNotFoundError(
            f"Model tidak ditemukan: {MODEL_PATH}"
        )

    base_options = python.BaseOptions(
        model_asset_path=str(MODEL_PATH)
    )

    options = vision.HandLandmarkerOptions(
        base_options=base_options,
        running_mode=vision.RunningMode.VIDEO,
        num_hands=2,
        min_hand_detection_confidence=0.5,
        min_hand_presence_confidence=0.5,
        min_tracking_confidence=0.5
    )

    camera = cv2.VideoCapture(CAMERA_INDEX)

    camera.set(
        cv2.CAP_PROP_FRAME_WIDTH,
        640
    )

    camera.set(
        cv2.CAP_PROP_FRAME_HEIGHT,
        480
    )

    if not camera.isOpened():
        raise RuntimeError(
            "Kamera tidak dapat dibuka. "
            "Coba ubah nilai CAMERA_INDEX."
        )

    last_timestamp = 0

    try:
        with vision.HandLandmarker.create_from_options(
            options
        ) as landmarker:

            while True:
                success, frame = camera.read()

                if not success:
                    continue

                if MIRROR_INPUT:
                    frame = cv2.flip(frame, 1)

                rgb_frame = cv2.cvtColor(
                    frame,
                    cv2.COLOR_BGR2RGB
                )

                mp_image = mp.Image(
                    image_format=mp.ImageFormat.SRGB,
                    data=rgb_frame
                )

                timestamp = int(
                    time.monotonic() * 1000
                )

                if timestamp <= last_timestamp:
                    timestamp = last_timestamp + 1

                last_timestamp = timestamp

                result = landmarker.detect_for_video(
                    mp_image,
                    timestamp
                )

                display_hands = update_results(
                    result,
                    timestamp
                )

                for display_hand in display_hands:
                    draw_hand(
                        frame,
                        display_hand["landmarks"],
                        display_hand["handedness"],
                        display_hand["pinch"],
                        display_hand["pinchRatio"]
                    )

                cv2.putText(
                    frame,
                    (
                        f"Threshold: {PINCH_THRESHOLD:.2f} "
                        f"| Release: "
                        f"{PINCH_RELEASE_THRESHOLD:.2f}"
                    ),
                    (10, 25),
                    cv2.FONT_HERSHEY_SIMPLEX,
                    0.55,
                    (255, 255, 255),
                    2
                )

                cv2.putText(
                    frame,
                    "Press Q to stop",
                    (10, 50),
                    cv2.FONT_HERSHEY_SIMPLEX,
                    0.55,
                    (255, 255, 255),
                    2
                )

                cv2.imshow(
                    "Dual Hand Tracking",
                    frame
                )

                if cv2.waitKey(1) & 0xFF == ord("q"):
                    break

    finally:
        camera.release()
        cv2.destroyAllWindows()


# =========================================================
# PROGRAM UTAMA
# =========================================================

if __name__ == "__main__":
    print("=" * 50)
    print("DUAL HAND TRACKING SERVER")
    print("Version:", SERVER_VERSION)
    print("Mirror input:", MIRROR_INPUT)
    print("Swap handedness:", SWAP_HANDEDNESS)
    print("Pinch threshold:", PINCH_THRESHOLD)
    print(
        "Pinch release threshold:",
        PINCH_RELEASE_THRESHOLD
    )
    print("=" * 50)

    flask_thread = threading.Thread(
        target=run_flask,
        daemon=True
    )

    flask_thread.start()

    print(
        f"Dual-hand endpoint: "
        f"http://127.0.0.1:{SERVER_PORT}/hands"
    )

    print(
        f"Health endpoint: "
        f"http://127.0.0.1:{SERVER_PORT}/health"
    )

    tracking_loop()
