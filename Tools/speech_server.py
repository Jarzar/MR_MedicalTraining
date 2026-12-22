"""Local-only speech transcription. Run with Tools/.venv/Scripts/python.exe."""
import io
import logging
import os
import threading
import wave
from pathlib import Path

import numpy as np
from flask import Flask, jsonify, request
from faster_whisper import WhisperModel

app = Flask(__name__)
app.config['MAX_CONTENT_LENGTH'] = 2 * 1024 * 1024
lock = threading.Lock()
model = None
MODEL_NAME = os.environ.get('SPEECH_MODEL', 'base.en')


@app.get('/health')
def health():
    return jsonify(status='ready' if model is not None else 'loading', model=MODEL_NAME)


@app.post('/transcribe')
def transcribe():
    audio = request.files.get('audio')
    if audio is None:
        return jsonify(error='Audio file is missing.'), 400
    try:
        with wave.open(io.BytesIO(audio.read()), 'rb') as wav:
            channels, width, rate = wav.getnchannels(), wav.getsampwidth(), wav.getframerate()
            frames = wav.getnframes()
            if width != 2 or channels not in (1, 2) or not 8000 <= rate <= 96000:
                return jsonify(error='Send mono/stereo PCM16 WAV audio.'), 400
            if not 0.25 <= frames / rate <= 15:
                return jsonify(error='Record between 0.25 and 15 seconds.'), 400
            samples = np.frombuffer(wav.readframes(frames), dtype='<i2')
            if samples.size != frames * channels:
                return jsonify(error='Incomplete WAV audio.'), 400
            if samples.size == 0 or np.max(np.abs(samples.astype(np.int32))) < 100:
                return jsonify(text='')
    except (wave.Error, EOFError, ValueError):
        return jsonify(error='Invalid WAV audio.'), 400
    if model is None:
        return jsonify(error='Speech model is still loading.'), 503
    if not lock.acquire(blocking=False):
        return jsonify(error='Speech service is busy. Please retry.'), 429
    try:
        # Decode the original WAV so its sample rate is resampled correctly.
        wav_bytes = io.BytesIO()
        with wave.open(wav_bytes, 'wb') as wav:
            wav.setnchannels(channels)
            wav.setsampwidth(2)
            wav.setframerate(rate)
            wav.writeframes(samples.tobytes())
        wav_bytes.seek(0)
        segments, _ = model.transcribe(wav_bytes, language='en', vad_filter=True,
                                       vad_parameters={'speech_pad_ms': 400},
                                       condition_on_previous_text=False, temperature=0.0,
                                       beam_size=5)
        text = ' '.join(s.text.strip() for s in segments).strip()
        if len(text) > 300:
            return jsonify(error='Question is too long. Please use a shorter recording.'), 422
        return jsonify(text=text)
    except Exception:
        logging.exception('Transcription failed')
        return jsonify(error='Unable to transcribe audio. Please retry.'), 500
    finally:
        lock.release()


if __name__ == '__main__':
    logging.basicConfig(level=logging.INFO)
    cache = Path(__file__).resolve().parent / '.speech_models'
    print(f'Loading speech model {MODEL_NAME} (first use requires a download)...', flush=True)
    model = WhisperModel(MODEL_NAME, device='cpu',
                         compute_type='int8', download_root=str(cache), cpu_threads=4)
    print('Speech ready: http://127.0.0.1:5003', flush=True)
    app.run(host='127.0.0.1', port=5003, debug=False, threaded=True)
