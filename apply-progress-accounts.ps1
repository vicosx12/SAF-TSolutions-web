param([string]$ProjectRoot='.')
$ErrorActionPreference='Stop';$root=(Resolve-Path $ProjectRoot).Path
Copy-Item "$PSScriptRoot\database\011_d406_import_progress.sql" "$root\database\011_d406_import_progress.sql" -Force
Copy-Item "$PSScriptRoot\src\SAFTValidator.Api\D406QueryEndpoints.cs" "$root\src\SAFTValidator.Api\D406QueryEndpoints.cs" -Force
Copy-Item "$PSScriptRoot\src\SAFTValidator.Api\wwwroot\accounts.html" "$root\src\SAFTValidator.Api\wwwroot\accounts.html" -Force
$p="$root\src\SAFTValidator.Api\Program.cs";$s=Get-Content $p -Raw
if($s -notmatch 'app.MapD406Queries\(\)'){$s=$s.Replace('app.MapD406();','app.MapD406();'+"`r`n"+'app.MapD406Queries();');Set-Content $p $s}
Write-Host 'Patch persistent progress + counts + Accounts page aplicat.' -ForegroundColor Green
