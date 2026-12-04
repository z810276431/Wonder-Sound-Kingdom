param([string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot), [switch]$MissingOnly)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Speech
$catalog = Get-Content -LiteralPath (Join-Path $ProjectRoot 'Assets\_Project\Resources\VoiceCatalog.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$destination = Join-Path $ProjectRoot 'Assets\_Project\Resources\Voice'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$speech = New-Object System.Speech.Synthesis.SpeechSynthesizer
try {
    $voice = $speech.GetInstalledVoices() | Where-Object { $_.Enabled -and $_.VoiceInfo.Culture.Name -eq 'zh-CN' } | Select-Object -First 1
    if ($null -eq $voice) { throw 'A Simplified Chinese Windows speech voice is required to regenerate these clips.' }
    $speech.SelectVoice($voice.VoiceInfo.Name)
    $speech.Rate = -1
    $speech.Volume = 85
    $format = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(24000, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
    foreach ($entry in $catalog.entries) {
        $target = Join-Path $destination ($entry.id + '.wav')
        if ($MissingOnly -and (Test-Path -LiteralPath $target)) { continue }
        $speech.SetOutputToWaveFile($target, $format)
        $speech.Speak($entry.text)
        $speech.SetOutputToNull()
    }
    Write-Output ('Generated {0} offline Chinese voice clips using {1}.' -f $catalog.entries.Count, $voice.VoiceInfo.Name)
} finally { $speech.Dispose() }
