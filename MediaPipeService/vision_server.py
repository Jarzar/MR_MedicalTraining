import io
import os
import time

import mediapipe as mp
import numpy as np
from fastapi import FastAPI, File, HTTPException, UploadFile
from PIL import Image

MODEL_PATH = os.getenv(
    "MODEL_PATH",
    "models/efficientnet_lite0_int8.tflite")
CONFIDENCE_THRESHOLD = float(
    os.getenv("CONFIDENCE_THRESHOLD", "0.30"))

BaseOptions = mp.tasks.BaseOptions
ImageClassifier = mp.tasks.vision.ImageClassifier
ImageClassifierOptions = mp.tasks.vision.ImageClassifierOptions
RunningMode = mp.tasks.vision.RunningMode

options = ImageClassifierOptions(
    base_options=BaseOptions(model_asset_path=MODEL_PATH),
    running_mode=RunningMode.IMAGE,
    max_results=5)

classifier = ImageClassifier.create_from_options(options)
app = FastAPI(title="NFU MediaPipe Vision Service")


@app.get("/health")
def health():
    return {
        "status": "ok",
        "model": MODEL_PATH,
        "threshold": CONFIDENCE_THRESHOLD
    }


@app.post("/classify")
async def classify(file: UploadFile = File(...)):
    if file.content_type not in {"image/jpeg", "image/png"}:
        raise HTTPException(
            status_code=415,
            detail="Gunakan JPEG atau PNG.")

    image_bytes = await file.read()
    if not image_bytes:
        raise HTTPException(status_code=400, detail="File kosong.")

    try:
        pil_image = Image.open(io.BytesIO(image_bytes)).convert("RGB")
    except Exception as error:
        raise HTTPException(
            status_code=400,
            detail=f"Gambar tidak dapat dibaca: {error}")

    numpy_image = np.asarray(pil_image)
    mp_image = mp.Image(
        image_format=mp.ImageFormat.SRGB,
        data=numpy_image)

    started = time.perf_counter()
    result = classifier.classify(mp_image)
    latency_ms = (time.perf_counter() - started) * 1000.0

    if not result.classifications:
        return {
            "label": "Unknown",
            "confidence": 0.0,
            "latency_ms": latency_ms,
            "is_unknown": True
        }

    categories = result.classifications[0].categories
    if not categories:
        return {
            "label": "Unknown",
            "confidence": 0.0,
            "latency_ms": latency_ms,
            "is_unknown": True
        }

    top = categories[0]
    label = (
        top.display_name
        or top.category_name
        or f"class_{top.index}")

    is_unknown = top.score < CONFIDENCE_THRESHOLD
    return {
        "label": "Unknown" if is_unknown else label,
        "confidence": float(top.score),
        "latency_ms": latency_ms,
        "is_unknown": is_unknown
    }