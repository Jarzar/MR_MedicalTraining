param(
    [string]$Voice = 'af_heart',
    [double]$Speed = 1.0
)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/.venv-kokoro/Scripts/python.exe" "$PSScriptRoot/patient_tts_server.py" --voice $Voice --speed $Speed
if ($LASTEXITCODE -ne 0) { throw 'Patient voice server stopped. Check the message above and whether port 5004 is already in use.' }
