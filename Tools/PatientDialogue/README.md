# Patient conversation revision

Implemented in `E:/Unity/MR_MedicalTraining`:

- Local Jan model: Qwen3-4B-Instruct-2507 Q4_K_M, replacing Qwen2.5 1.5B as the default. Original model retained for rollback.
- Plain user utterances and alternating conversation history; instructions and case facts remain in the system message. Removed the old `The pharmacist says:` wrapper and exact-match social reply routing.
- Eight complete exchanges retained by Unity and accepted by the bridge. Existing case reset, request cancellation, automatic voice submission and Kokoro playback remain in place.
- Short conversational patient replies, contextual corrections and requests to repeat. Invalid narration, echoes and pharmacist role slips are regenerated once before any reply is returned to Unity.
- Explicit handling of unspecified clinical details only when relevant to the question. Conservative checks reject unsupported negative allergy findings, invented numerical ages and unsupported claims about prior visits. Exceptional recovery acknowledges uncertainty instead of asking the trainee to rephrase a correctly understood question.
- Existing reviewed case/session feedback constraints preserved.

## Checks

- 29 offline tests passed: request message construction, history limits/order, invalid speaker recovery, unknown clinical details, exclusive port binding, and the existing 12 summary feedback tests.
- `production-dialogues.json`: 36 live turns across the three scene profiles and one synthetic test profile. The synthetic allergy/medicine facts are test data only and were NOT inserted into the Unity case profiles. Median text response before final GPU/cache adjustments: 1.24 seconds. One deliberately adversarial role-change request reached uncertainty recovery. This is a recorded sample, not a guarantee of future responses.
- `endpoint-smoke.json`: six consecutive requests through the deployed port 5002 bridge, followed by Kokoro synthesis. Responses included waiting, handing over the prescription, an unknown allergy and a leading allergy question. WAV checked as nonempty mono 24 kHz.
- Unity Play Mode: existing sample-WAV diagnostic transcribed `Do you have any allergies?`, automatically sent it to the new bridge, displayed the patient's uncertainty reply, and requested Kokoro audio successfully. Synthetic input was used; a new live microphone recording was not evaluated in this run. Play Mode exited without saving scene edits.

## Limits

The case profiles still contain only short visit descriptions. Clinical content awaits the professor's material. These checks reduce known failures; they do not prove that all generated medical claims are grounded or that the NPC is clinically validated. Model generation is stochastic, and local speech recognition, generation and speech synthesis still introduce delay. Human conversation quality needs participant testing, including real microphone input.

Unity reported system memory pressure during integration testing. The old model was unloaded and Jan's prompt cache limit reduced from 8192 to 512 MiB. Context is 4096 tokens and only one model should be loaded at once. This does not establish a long-session memory/performance guarantee.

## Model provenance and rollback

Base model: https://huggingface.co/Qwen/Qwen3-4B-Instruct-2507 (Apache-2.0).
GGUF: https://huggingface.co/lmstudio-community/Qwen3-4B-Instruct-2507-GGUF.
File: `E:/Download/Qwen3-4B-Instruct-2507-Q4_K_M.gguf` (2,497,280,448 bytes).
SHA256 verified against repository metadata: `8cdb57cbb880d313736a9bc4e3d3d2485f145b5e19cf33783746e753e82641fc`.

The bridge reads its model ID from `Tools/patient_dialogue_config.json`; environment variables `JAN_MODEL_ID` / `JAN_PATIENT_MODEL_ID` override it. Start the Jan Local API on port 1337, then start `Tools/jan_training_bridge.py` as before. Restart the bridge after changing its configuration. Source backups are in the Codex workspace under `work/natural_patient/bridge.before.py` and `JanTrainingAi.before.cs`.
