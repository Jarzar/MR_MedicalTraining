"""Local Kokoro speech adapter; keeps Unity's existing /synthesize contract."""
import argparse
import io
import logging
import threading
import time
from pathlib import Path

import onnxruntime as ort
import soundfile as sf
from flask import Flask, Response, jsonify, request
from kokoro_onnx import Kokoro
from werkzeug.serving import make_server


def create_app(engine, voice="af_heart", speed=1.0):
    app = Flask(__name__)
    app.config["MAX_CONTENT_LENGTH"] = 16 * 1024
    gate = threading.Lock()

    @app.get("/health")
    def health():
        return jsonify(status="ready", engine="kokoro-82m", voice=voice,
                       speed=speed, sample_rate=24000)

    @app.post("/synthesize")
    def synthesize():
        data = request.get_json(silent=True)
        text = data.get("text") if isinstance(data, dict) else None
        if not isinstance(text, str) or not text.strip():
            return jsonify(error="A non-empty text string is required."), 400
        text = text.strip()
        if len(text) > 1200:
            return jsonify(error="Patient reply exceeds 1200 characters."), 400
        if not gate.acquire(blocking=False):
            return jsonify(error="Patient voice is busy. Please retry."), 503
        started = time.perf_counter()
        try:
            samples, rate = engine.create(text, voice=voice, speed=speed, lang="en-us")
            if len(samples) == 0:
                raise ValueError("Speech model returned empty audio")
            wav = io.BytesIO()
            sf.write(wav, samples, rate, format="WAV", subtype="PCM_16")
            elapsed = time.perf_counter() - started
            app.logger.info("Synthesized %d characters in %.2fs (%s)", len(text), elapsed, voice)
            return Response(wav.getvalue(), mimetype="audio/wav", headers={
                "X-TTS-Engine": "kokoro-82m", "X-TTS-Voice": voice,
                "X-Synthesis-Seconds": f"{elapsed:.3f}", "Cache-Control": "no-store"})
        except Exception:
            app.logger.exception("Patient speech synthesis failed")
            return jsonify(error="Patient speech synthesis failed."), 500
        finally:
            gate.release()

    return app


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=5004)
    parser.add_argument("--voice", default="af_heart")
    parser.add_argument("--speed", type=float, default=1.0)
    parser.add_argument("--threads", type=int, default=4)
    args = parser.parse_args()
    if not 0.7 <= args.speed <= 1.3 or not 1 <= args.threads <= 8:
        parser.error("speed must be 0.7-1.3 and threads 1-8")
    logging.basicConfig(level=logging.INFO)
    folder = Path(__file__).resolve().parent / "TTSVoices" / "Kokoro"
    options = ort.SessionOptions()
    options.intra_op_num_threads = args.threads
    options.inter_op_num_threads = 1
    session = ort.InferenceSession(str(folder / "kokoro-v1.0.onnx"),
                                   sess_options=options, providers=["CPUExecutionProvider"])
    engine = Kokoro.from_session(session, str(folder / "voices-v1.0.bin"))
    if args.voice not in engine.get_voices():
        parser.error("Unknown voice: " + args.voice)
    # Warm inference before accepting Unity requests.
    engine.create("I'm here to collect my prescription.", voice=args.voice,
                  speed=args.speed, lang="en-us")
    app = create_app(engine, args.voice, args.speed)
    server = make_server("127.0.0.1", args.port, app, threaded=True)
    logging.info("Patient voice ready at http://127.0.0.1:%d (%s)", args.port, args.voice)
    server.serve_forever()


if __name__ == "__main__":
    main()
