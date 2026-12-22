# AI-assisted pharmacy training simulator

Unity desktop prototype for a pharmacy training workflow: patient conversation, prescription review, medicine selection, tray handling, dispensing, and recorded evaluation results.

Voice pipeline: **Unity microphone → Faster-Whisper → Python bridge → Jan / Qwen3 4B → Kokoro → Unity audio**.

## Start here

- Unity version: **2022.3.62f1**.
- Python used for the supplied dependency locks: **3.12.6 x64, Windows**.
- Demo scene: **`Assets/Scenes/15_VRDesktopAvatar.unity`**.
- Included: 3D environment, patient character, textures, materials, prefabs, scenes, C# scripts, Python source and dependency locks.
- Download separately: Qwen, Kokoro weights/voices, and Whisper's model cache. No Git LFS is required for the files in this prepared repository.

Clinical cases are placeholders. Generated dialogue can be inaccurate. This is a desktop prototype; clinical validation and headset deployment have not been established.

## 1. Clone/open the project

Clone the repository with GitHub Desktop or download and extract its source ZIP. Open the folder containing `Assets`, `Packages`, and `ProjectSettings` through Unity Hub using Unity 2022.3.62f1. Allow Unity to restore packages and regenerate Library.

Keep all `.meta` files. The 3D models, textures and Unity references are included in the repository.

Open scene **15_VRDesktopAvatar** explicitly before pressing Play. The preserved Build Settings currently enable `01_DeviceSmokeTest.unity`; that list does not produce the current demo automatically. Configure platform/scene selection in your own copy if you later make a build. The initial verification should use Editor Play Mode.

Earlier Android/Moverio/XR assets are retained. Install matching Unity modules if required, or select the Windows desktop build target in your copy for desktop testing. Resolve Console compilation errors before starting the demo.

## 2. Install Python dependencies

Install Python 3.12 x64 with the Windows `py` launcher. Open PowerShell in the repository's `Tools` folder:

```powershell
py -3.12 --version
py -3.12 -m venv .venv
.\.venv\Scripts\python.exe -m pip install --upgrade pip
.\.venv\Scripts\python.exe -m pip install -r requirements-lock-speech.txt
py -3.12 -m venv .venv-kokoro
.\.venv-kokoro\Scripts\python.exe -m pip install --upgrade pip
.\.venv-kokoro\Scripts\python.exe -m pip install -r requirements-lock-kokoro.txt
```

These locks capture the original installed environments. The shorter original requirements files remain available. Recreate venvs on each computer; activation is unnecessary when invoking their Python executable directly. If `py` is unavailable, use the full path to your Python 3.12 executable.

Internet access is required for software/packages and the initial model downloads. The receiving machine's package installation, drivers and audio devices still need verification. If a native DLL fails to load, check Python x64 and the runtime required by the reported package, including Microsoft's x64 Visual C++ redistributable where applicable.

## 3. Download model files

Download the exact filenames below. Large AI weights and caches are excluded by `.gitignore`; do not commit them. File sizes/checksums are recorded in [`Tools/ai_models.json`](Tools/ai_models.json).

| Component | File/model | Destination |
|---|---|---|
| Jan language model | `Qwen3-4B-Instruct-2507-Q4_K_M.gguf` | Any stable local folder, then import it into Jan |
| Kokoro voice model | `kokoro-v1.0.onnx` | `Tools/TTSVoices/Kokoro/` |
| Kokoro voice bank | `voices-v1.0.bin` | `Tools/TTSVoices/Kokoro/` |
| Faster-Whisper | `Systran/faster-whisper-base.en` | Downloaded automatically to `Tools/.speech_models` on first startup |

### Qwen: download and import into Jan

- [Download the GGUF file](https://huggingface.co/lmstudio-community/Qwen3-4B-Instruct-2507-GGUF/resolve/main/Qwen3-4B-Instruct-2507-Q4_K_M.gguf)
- [GGUF repository](https://huggingface.co/lmstudio-community/Qwen3-4B-Instruct-2507-GGUF)
- [Original Qwen model](https://huggingface.co/Qwen/Qwen3-4B-Instruct-2507)

The file is approximately **2.50 GB**. Keep it at the location imported by Jan. Its expected SHA256 is:

```text
8cdb57cbb880d313736a9bc4e3d3d2485f145b5e19cf33783746e753e82641fc
```

Check a downloaded file with `Get-FileHash -Algorithm SHA256 -LiteralPath 'your-model-path.gguf'`.

### Kokoro: download both files

- [kokoro-v1.0.onnx](https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.1/kokoro-v1.0.onnx)
- [voices-v1.0.bin](https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.1/voices-v1.0.bin)
- [Matching release: model-files-v1.1](https://github.com/thewh1teagle/kokoro-onnx/releases/tag/model-files-v1.1)

**Use the v1.1 release above even though the filenames say v1.0.** The earlier release contains a different ONNX file. Do not substitute a quantized model or rename unrelated weights for the initial reproduction.

From the `Tools` folder, these commands create the destination and download the files:

```powershell
New-Item -ItemType Directory -Force .\TTSVoices\Kokoro | Out-Null
curl.exe -L --fail --output .\TTSVoices\Kokoro\kokoro-v1.0.onnx https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.1/kokoro-v1.0.onnx
curl.exe -L --fail --output .\TTSVoices\Kokoro\voices-v1.0.bin https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.1/voices-v1.0.bin
```

Expected SHA256:

```text
kokoro-v1.0.onnx  beb0d1848dee9a49da392cc3df26958d46cfa35d321edf434f52949153f0df3a
voices-v1.0.bin   bca610b8308e8d99f32e6fe4197e7ec01679264efed0cac9140fe9c29f1fbf7d
```

If curl fails, delete only the incomplete download in your own copy and retry. Do not start the service until both files are complete and their hashes match.

### Whisper: first-run download

[`speech_server.py`](Tools/speech_server.py) loads **base.en**, English, CPU int8, four CPU threads. On first run, Faster-Whisper downloads the converted model from [Systran/faster-whisper-base.en](https://huggingface.co/Systran/faster-whisper-base.en) into `Tools/.speech_models`. Wait for the ready message before sending audio. The optional `small.en` model is not included.

For offline reuse, an existing matching `.speech_models` cache from the separate full handover package can be placed in Tools. It remains ignored by Git. Small earlier-prototype models are retained in `Assets/HandTrackingServer` and `MediaPipeService`; they are separate from these downloadable voice-conversation weights.

## 4. Configure Jan

Install [Jan](https://jan.ai/), import the downloaded Qwen GGUF in its local llama.cpp provider, and load it. Start the Local API Server at **127.0.0.1:1337**, API prefix **/v1**. UI labels may differ by Jan release. See the [Local API guide](https://docs.jan.ai/desktop/api-server).

Check the actual model ID:

```powershell
Invoke-RestMethod http://127.0.0.1:1337/v1/models | ConvertTo-Json -Depth 5
```

The expected model ID is `Qwen3-4B-Instruct-2507-Q4_K_M.gguf`. If Jan assigns a different ID, update **`model`** in [`Tools/patient_dialogue_config.json`](Tools/patient_dialogue_config.json), then restart the bridge. Jan controls where the GGUF is stored. This GitHub copy removes the original machine's informational `modelPath` field.

The original tuning notes are 4096 context tokens, GPU layers 99, one loaded model and 512 MiB prompt RAM cache. These fields in the JSON do not configure Jan automatically. Adjust GPU offload to your hardware and expect longer processing on CPU. Whisper and Kokoro use CPU in the supplied services. Prior tests encountered memory pressure; these settings are not a memory guarantee.

If Jan requires an API key, set `JAN_API_KEY` in the bridge terminal using your own key. Do not commit credentials. Old `JAN_MODEL_ID` / `JAN_PATIENT_MODEL_ID` environment variables override the JSON; clear unintended overrides when troubleshooting.

## 5. Start services

Open three PowerShell terminals in **Tools** and keep them open:

**A — bridge, port 5002:**

```powershell
.\.venv\Scripts\python.exe -B .\jan_training_bridge.py
```

**B — transcription, port 5003:**

```powershell
.\.venv\Scripts\python.exe -B .\speech_server.py
```

**C — patient voice, port 5004:**

```powershell
.\.venv-kokoro\Scripts\python.exe -B .\patient_tts_server.py --voice af_heart --speed 1.0
```

The bridge only needs standard-library Python; reusing the Whisper venv avoids a machine-specific interpreter path. The optional `start_speech.ps1` and `start_patient_voice.ps1` use relative paths after the venvs are created. Direct Python commands avoid needing to change PowerShell execution policy.

Check from another terminal:

```powershell
Invoke-RestMethod http://127.0.0.1:5002/health
Invoke-RestMethod http://127.0.0.1:5003/health
Invoke-RestMethod http://127.0.0.1:5004/health
```

5002 should say bridge-running; it does not prove Jan inference is available. 5003 and 5004 should be ready. Kokoro should report `af_heart` and 24 kHz output.

## 6. Try the demo

Open scene 15 in Unity and enter Play Mode. Start training. Use WASD/arrow keys to move, hold the right mouse button to look, and follow the on-screen E prompts at stations. Left click operates UI and medicine selection.

At Talk to patient, hold **V**, ask a short English question, and release. The transcript is submitted automatically, followed by a patient bubble and synthesized speech. Allow microphone access if requested. Try “How can I help you today?” and “Did you bring your prescription?” Suggested questions are also available. Ask again cancels/retries a voice turn.

Continue through prescription review, medicine selection and dispensing. H opens help, R toggles carried prescription reading when available, and Esc releases mouse look/closes reading as applicable. Follow current UI prompts for tray actions. Exit Play Mode before editing the scene.

Results are exported under Unity's `Application.persistentDataPath` in `EvaluationResults`; Windows typically uses `%USERPROFILE%\AppData\LocalLow\Jarzar\MR Medical Training\EvaluationResults`. Actual participant/session exports are not part of this repository. Unity's rules determine scores; AI feedback does not change the score.

## 7. Verification

Run offline tests from Tools after installing dependencies:

```powershell
.\.venv\Scripts\python.exe -B -m unittest discover -s PatientDialogue -p 'test_*.py'
.\.venv\Scripts\python.exe -B SpeechTests/test_speech_server.py speech_server.py
.\.venv-kokoro\Scripts\python.exe -B -m unittest test_patient_tts.py
```

With the models and all services ready, test a sample and the HTTP pipeline:

```powershell
curl.exe -F 'audio=@SpeechTests/question.wav' http://127.0.0.1:5003/transcribe
.\.venv\Scripts\python.exe -B .\PatientDialogue\endpoint_smoke.py
```

The sample asks about allergies. The endpoint test writes `endpoint-smoke.json` in your working copy and requests WAV data; it does not play audio through speakers. Generated dialogue-test records are ignored by Git.

Offline tests exercise mock engines and request handling; they do not establish microphone accuracy, response quality, fresh-machine setup, or clinical validity.

## 8. Source map and earlier work

| File/location | Role |
|---|---|
| `Assets/_Project/Script/Training/MultiCaseTrainingController.cs` | Cases and training stages |
| `Assets/_Project/Script/UI/ClinicalTrainingWorkspace.cs` | Training panels and patient bubble |
| `Assets/_Project/Script/DesktopVR/JanTrainingAi.cs` | Case facts, history, bridge requests |
| `Assets/_Project/Script/UI/PatientSpeechInput.cs` | Recording, WAV, transcription, auto submit |
| `Assets/_Project/Script/UI/PatientVoiceOutput.cs` | TTS download and playback |
| `Assets/_Project/Script/UI/PatientAvatarMotion.cs` | Blinking and amplitude-based mouth motion |
| `Assets/_Project/Script/Evaluation/EvaluationManager.cs` | Evaluation results |
| `Assets/_Project/Script/Logging/SessionLogger.cs` | Event logging |
| `Tools/` | Current voice-conversation services |

Older scenes and hand-tracking source/model remain in `Assets/HandTrackingServer`. `MediaPipeService` contains an earlier image-classification API and model. Their captured requirements are retained, but they are not needed or started for the current desktop scene. Run any legacy service from its own directory after reviewing its configuration. No RFID/digital-twin hardware implementation is added by this repository preparation.

Historical review notes in `Tools/PatientDialogue` may describe the original author's machine. Use this root README for setup on another computer.

## 9. Common problems

- Connection refused: check the relevant terminal/port; the bridge does not launch Jan.
- Address in use: identify an existing instance rather than launching duplicates.
- HTTP 401/404 from Jan: check API authentication and the actual model ID.
- Missing voice: verify both Kokoro files and hashes, port 5004, and Unity audio settings.
- Missing transcription: check the microphone, recording duration, port 5003 and the displayed transcript.
- Poor replies: distinguish transcription mistakes from language-model mistakes; case profiles are incomplete.
- Memory pressure: use one model, bounded cache and suitable offload settings.
- A build opens the device smoke test: configure the scene list; use Editor scene 15 for the initial demo.
- Headset networking: 127.0.0.1 points to that device, not the computer hosting Python. A separate-device deployment is not configured here.

## 10. GitHub workflow

Use GitHub Desktop to add the prepared folder as an existing repository. Review Changes, enter an initial commit message, and commit to main. Then choose Publish repository when ready. Keeping the repository private is suitable for the research handover. This preparation does not create a remote or upload anything.

If you extracted the separate GitHub-ready ZIP, it intentionally contains no `.git` history. In GitHub Desktop, use Add local repository and create a repository in that folder if prompted. Avoid creating a second nested project folder.

Review Changes before committing. Keep Assets, Packages, ProjectSettings, source, dependency locks, and this README. Keep `.meta` files alongside their assets. Models, caches, venvs, results, logs and builds are ignored. Do not commit the full handover ZIPs.

This source copy is below GitHub's per-file limit and does not need LFS for its current contents. New large assets may require a different storage arrangement. [GitHub size limits](https://docs.github.com/en/repositories/working-with-files/managing-large-files/about-large-files-on-github).

## Third-party notices

Retain existing asset licenses/import notes, including Microsoft Rocketbox under `Assets/ThirdParty/MicrosoftRocketbox`. Model-license copies and provenance links are in `THIRD_PARTY_MODEL_LICENSES` and `Tools/ai_models.json`. The prepared repository does not assign a new blanket license to the original project or its third-party assets.
