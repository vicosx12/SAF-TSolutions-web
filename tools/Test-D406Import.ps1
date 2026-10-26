param([string]$BaseUrl='http://localhost:4493',[string]$XmlPath='C:\Users\Admin\Downloads\D406_6472592_31-08-2026_Inf.xml')
$ErrorActionPreference='Stop'
if(!(Test-Path -LiteralPath $XmlPath)){throw 'XML file not found'}
Invoke-RestMethod "$BaseUrl/health" | Out-Host
$body=Join-Path $env:TEMP ('d406-response-'+[guid]::NewGuid()+'.json')
try {
 $http=& curl.exe -sS -o $body -w '%{http_code}' -F "file=@$XmlPath;type=application/xml" "$BaseUrl/api/import/d406"
 if($LASTEXITCODE -ne 0){throw 'curl transport failed'}
 $raw=Get-Content $body -Raw
 Write-Host "HTTP $http";Write-Host $raw
 if([int]$http -lt 200 -or [int]$http -ge 300){throw 'Import HTTP failure; response printed above'}
 $result=$raw|ConvertFrom-Json
 if($result.status -ne 'Completed'){throw 'Import not Completed'}
 $id=[guid]::Parse($result.runId)
 $db=Invoke-RestMethod "$BaseUrl/api/runs/$id/import/counts"
 $expected=@{accounts=415;parties=153;taxCodes=10;uoms=35;products=184;transactions=1864;transactionLines=1864;invoices=122;invoiceLines=305;payments=142;paymentLines=142}
 $checks=foreach($key in $expected.Keys){$actual=$db.$key;[pscustomobject]@{Field=$key;Expected=$expected[$key];Actual=$actual;Pass=($null -ne $actual -and $actual -eq $expected[$key])}}
 $checks|Sort-Object Field|Format-Table|Out-Host
 if($checks|Where-Object {!$_.Pass}){throw 'Firebird count mismatch'}
 Write-Host "COUNTS PASS. RunId=$id" -ForegroundColor Green
 Write-Host 'Progress is checked separately; old importer may not persist D406_IMPORT.'
 try {Invoke-RestMethod "$BaseUrl/api/import/d406/$id/progress"|ConvertTo-Json -Depth 6|Out-Host}catch{Write-Warning $_.Exception.Message}
 Start-Process "$BaseUrl/documents.html?runId=$id&module=ledger"
} finally {Remove-Item $body -Force -ErrorAction SilentlyContinue}
