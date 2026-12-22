import importlib.util
import io
import pathlib
import sys
import unittest
import wave

spec = importlib.util.spec_from_file_location('speech_server', sys.argv[1])
server = importlib.util.module_from_spec(spec)
spec.loader.exec_module(server)
sys.argv = sys.argv[:1]


def wav(duration=1, rate=16000):
    data = io.BytesIO()
    with wave.open(data, 'wb') as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(rate)
        f.writeframes(b'\0\0' * int(duration * rate))
    data.seek(0)
    return data


class SpeechTests(unittest.TestCase):
    def setUp(self):
        self.client = server.app.test_client()

    def post(self, audio):
        return self.client.post('/transcribe', data={'audio': (audio, 'question.wav')})

    def test_missing_file(self):
        self.assertEqual(self.client.post('/transcribe').status_code, 400)

    def test_invalid_audio(self):
        self.assertEqual(self.post(io.BytesIO(b'not audio')).status_code, 400)

    def test_silence_returns_no_text(self):
        self.assertEqual(self.post(wav()).json, {'text': ''})

    def test_short_audio_rejected(self):
        self.assertEqual(self.post(wav(0.1)).status_code, 400)

    def test_long_audio_rejected(self):
        self.assertEqual(self.post(wav(17)).status_code, 400)

    def test_oversized_request(self):
        self.assertEqual(self.post(io.BytesIO(b'0' * (3 * 1024 * 1024))).status_code, 413)


unittest.main()
