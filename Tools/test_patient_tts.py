import io
import unittest
import wave

import numpy as np
from patient_tts_server import create_app


class Engine:
    fail = False

    def create(self, text, **kwargs):
        if self.fail:
            raise RuntimeError("Simulated inference failure")
        return np.zeros(2400, dtype=np.float32), 24000


class PatientVoiceTests(unittest.TestCase):
    def setUp(self):
        self.engine = Engine()
        self.client = create_app(self.engine).test_client()

    def test_contract_and_pcm_wav(self):
        reply = self.client.post('/synthesize', json={'text': 'Hello.'})
        self.assertEqual(reply.status_code, 200)
        self.assertEqual(reply.mimetype, 'audio/wav')
        with wave.open(io.BytesIO(reply.data), 'rb') as wav:
            self.assertEqual((wav.getframerate(), wav.getsampwidth(), wav.getnchannels()), (24000, 2, 1))

    def test_invalid_requests(self):
        for payload in ({}, [], {'text': 3}, {'text': ' '}, {'text': 'x' * 1201}):
            self.assertEqual(self.client.post('/synthesize', json=payload).status_code, 400)

    def test_failure_releases_inference_lock(self):
        self.engine.fail = True
        self.assertEqual(self.client.post('/synthesize', json={'text': 'Hello.'}).status_code, 500)
        self.engine.fail = False
        self.assertEqual(self.client.post('/synthesize', json={'text': 'Try again.'}).status_code, 200)


if __name__ == '__main__':
    unittest.main()
