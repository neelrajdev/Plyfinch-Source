# Regenerate the bundled PNG layers from the WPF scene drawings. Run after build.ps1.
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try{
    Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
    $assembly=[Reflection.Assembly]::LoadFrom("$PWD\dist\Plyfinch\Plyfinch.dll")
    $themes=$assembly.GetType("Checkpoint.ThemePreset").GetField("BuiltIns").GetValue($null)
    $method=$assembly.GetType("Checkpoint.Landscape").GetMethod('Create')
    New-Item -ItemType Directory -Force -Path .\Checkpoint\Scenes | Out-Null
    foreach($theme in $themes){
        $layers=$method.Invoke($null,@($theme,1.5))
        foreach($part in 'Sky','Shore'){
            $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
            $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($layers.$part))
            $stream=[IO.File]::Create("$PWD\Checkpoint\Scenes\$($theme.Name)-$part.png")
            try{$encoder.Save($stream)}finally{$stream.Dispose()}
        }
    }
}finally{Pop-Location}
