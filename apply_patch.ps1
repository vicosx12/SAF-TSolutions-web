param([Parameter(Mandatory=$true)][string]$ProjectRoot)
Copy-Item "$PSScriptRoot\src\*" "$ProjectRoot\src" -Recurse -Force
Copy-Item "$PSScriptRoot\database\*" "$ProjectRoot\database" -Recurse -Force
Copy-Item "$PSScriptRoot\tests\*" "$ProjectRoot\tests" -Recurse -Force
Copy-Item "$PSScriptRoot\docs\*" "$ProjectRoot\docs" -Recurse -Force
Write-Host 'D406 import foundation copied. Add project references and Firebird sink before enabling the endpoint.'
