# Bumps version.txt.
#   minor (default): 2.0.5 -> 2.1.0. After 2.9.x the next one is 3.0.0, never 2.10.0.
#   patch:           2.0.5 -> 2.0.6
#   major:           2.0.5 -> 3.0.0
param([ValidateSet('minor', 'patch', 'major')][string]$Part = 'minor')
$file = Join-Path $PSScriptRoot '..\version.txt'
$v = (Get-Content $file -Raw).Trim()
if ($v -notmatch '^(\d+)\.(\d+)\.(\d+)$') { throw "version.txt should hold a version like 2.0.5, found '$v'" }
$major = [int]$Matches[1]; $minor = [int]$Matches[2]; $patch = [int]$Matches[3]
switch ($Part) {
  'major' { $major++; $minor = 0; $patch = 0 }
  'minor' { $minor++; $patch = 0; if ($minor -ge 10) { $major++; $minor = 0 } }
  'patch' { $patch++ }
}
$new = "$major.$minor.$patch"
Set-Content -Path $file -Value $new -NoNewline
Write-Host "Version: $v -> $new"
