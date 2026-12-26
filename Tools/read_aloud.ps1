$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Speech
$text=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String([Console]::ReadLine()))
$speaker=New-Object System.Speech.Synthesis.SpeechSynthesizer
$stream=New-Object IO.MemoryStream
try {
    $speaker.SelectVoiceByHints([System.Speech.Synthesis.VoiceGender]::Female,[System.Speech.Synthesis.VoiceAge]::NotSet,0,[Globalization.CultureInfo]::GetCultureInfo("zh-CN"))
    $format=New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(16000,[System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen,[System.Speech.AudioFormat.AudioChannel]::Mono)
    $speaker.SetOutputToAudioStream($stream,$format)
    $speaker.Speak($text)
    $speaker.SetOutputToNull()
    [Console]::WriteLine([Convert]::ToBase64String($stream.ToArray()))
} finally {
    $speaker.Dispose()
    $stream.Dispose()
}
