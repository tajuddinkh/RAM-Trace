param([switch]$Verify)
$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'ProcessGuideContent.cs'))
$pattern='new GuideEntry\(@"((?:[^"]|"")*)",@"((?:[^"]|"")*)",@"((?:[^"]|"")*)",@"((?:[^"]|"")*)"\)'
$entries=[regex]::Matches($source,$pattern)
if ($entries.Count -eq 0) { throw 'No embedded guide entries recognised.' }
$version=[regex]::Match([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'RAMTrace.cs')),'AssemblyInformationalVersion\("([^"]+)"\)').Groups[1].Value
if (!$version) { throw 'Application informational version not found.' }
$parts=@(foreach($entry in $entries){
    $category=$entry.Groups[1].Value.Replace('""','"')
    $title=$entry.Groups[2].Value.Replace('""','"')
    $body=$entry.Groups[3].Value.Replace('""','"')
    ($category+"`n"+$title+"`n`n"+$body).Replace("`r`n","`n").Replace("`r","`n").Replace("`n","`r`n")
})
$text="RAM Trace Process Guide | V$version`r`n`r`n"+($parts -join "`r`n`r`n")+"`r`n"
$target=Join-Path $PSScriptRoot 'RAM_Trace_Process_Glossary.txt'
if($Verify){if([IO.File]::ReadAllText($target) -cne $text){throw 'Guide glossary differs from embedded source.'}; Write-Host "Guide verified: $($entries.Count) entries"}
else {[IO.File]::WriteAllText($target,$text,(New-Object System.Text.UTF8Encoding($false)));Write-Host "Guide regenerated: $($entries.Count) entries"}
