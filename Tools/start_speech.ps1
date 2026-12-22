param(
    [ValidateSet('base.en', 'small.en')]
    [string]$Model = 'base.en'
)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$previousSpeechModel = $env:SPEECH_MODEL
try {
    $env:SPEECH_MODEL = $Model
    & "$PSScriptRoot\.venv\Scripts\python.exe" "$PSScriptRoot\speech_server.py"
}
finally { $env:SPEECH_MODEL = $previousSpeechModel }
