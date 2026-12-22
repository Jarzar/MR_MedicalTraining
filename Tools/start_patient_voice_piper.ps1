# Optional previous voice; stop the active voice server before running.
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    & "$PSScriptRoot/.venv-tts/Scripts/python.exe" -m piper.http_server -m en_US-lessac-medium --data-dir TTSVoices --host 127.0.0.1 --port 5004
}
finally { Pop-Location }
