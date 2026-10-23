param([string]$ProjectRoot = ".")
$ErrorActionPreference = "Stop"
$root = (Resolve-Path $ProjectRoot).Path
$here = $PSScriptRoot
Copy-Item "$here\src\SAFTValidator.Domain\D406" "$root\src\SAFTValidator.Domain\" -Recurse -Force
Copy-Item "$here\src\SAFTValidator.Application\D406" "$root\src\SAFTValidator.Application\" -Recurse -Force
Copy-Item "$here\src\SAFTValidator.Infrastructure\D406" "$root\src\SAFTValidator.Infrastructure\" -Recurse -Force
Copy-Item "$here\src\SAFTValidator.Api\D406Endpoints.cs" "$root\src\SAFTValidator.Api\D406Endpoints.cs" -Force
Copy-Item "$here\database\010_d406_core.sql" "$root\database\010_d406_core.sql" -Force
Copy-Item "$here\docs\D406_REAL_INSPECTION.json" "$root\docs\D406_REAL_INSPECTION.json" -Force
Copy-Item "$here\tests\SAFTValidator.UnitTests\D406RealFileContractTests.cs" "$root\tests\SAFTValidator.UnitTests\D406RealFileContractTests.cs" -Force
$program = "$root\src\SAFTValidator.Api\Program.cs"
$p = Get-Content $program -Raw
if ($p -notmatch 'SAFTValidator.Application.D406') { $p = "using SAFTValidator.Application.D406;`r`n" + $p }
if ($p -notmatch 'AddSingleton<ID406ProgressStore') {
  $needle = 'var app=b.Build();'
  if ($p.Contains($needle)) { $p = $p.Replace($needle, 'b.Services.AddSingleton<ID406ProgressStore,InMemoryD406ProgressStore>();' + "`r`n" + $needle) }
  else { throw "Nu am gasit 'var app=b.Build();' in Program.cs" }
}
if ($p -notmatch 'app.MapD406\(\)') {
  $needle = 'app.Run();'
  if ($p.Contains($needle)) { $p = $p.Replace($needle, 'app.MapD406();' + "`r`n" + $needle) }
  else { throw "Nu am gasit app.Run() in Program.cs" }
}
Set-Content $program $p
$unit = "$root\tests\SAFTValidator.UnitTests\SAFTValidator.UnitTests.csproj"
$u = Get-Content $unit -Raw
if ($u -notmatch 'SAFTValidator.Infrastructure') {
  $needle = '<ProjectReference Include="../../src/SAFTValidator.Application/SAFTValidator.Application.csproj"/>'
  if ($u.Contains($needle)) { $u = $u.Replace($needle, $needle + '<ProjectReference Include="../../src/SAFTValidator.Infrastructure/SAFTValidator.Infrastructure.csproj"/>') }
  else { throw "Nu am gasit ProjectReference Application in UnitTests csproj" }
  Set-Content $unit $u
}
Write-Host "D406 overlay aplicat in $root" -ForegroundColor Green
Write-Host "Urmeaza: dotnet restore si dotnet build SAFTValidator.slnx -c Release" -ForegroundColor Cyan
