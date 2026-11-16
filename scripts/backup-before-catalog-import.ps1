$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$backupRoot=Join-Path (Get-Location) '.local/catalog-backups'
New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
$identifier=[guid]::NewGuid().ToString('N')
$backupPath=Join-Path $backupRoot ('before-all58-'+$identifier+'.dump')
$containerPath='/tmp/ripplers-backup-'+$identifier+'.dump'
$restoreName='ripplers_restore_'+$identifier
$containerId=(& docker compose ps -q postgres).Trim()
if(!$containerId){throw 'PostgreSQL container unavailable.'}
& docker compose exec -T postgres sh -c 'test "$POSTGRES_DB" = ripplers && pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB" -Fc -f "$1"' sh $containerPath
if($LASTEXITCODE -ne 0){throw 'Backup failed; import must stop.'}
& docker cp ($containerId+':'+$containerPath) $backupPath
if($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $backupPath)){throw 'Backup copy failed.'}
$created=$false
try{
 'CREATE DATABASE "'+$restoreName+'";' | docker compose exec -T postgres sh -c 'psql -U "$POSTGRES_USER" -d postgres -v ON_ERROR_STOP=1' | Out-Null
 if($LASTEXITCODE -ne 0){throw 'Recovery database creation failed.'};$created=$true
 & docker compose exec -T postgres sh -c 'pg_restore -U "$POSTGRES_USER" -d "$1" --exit-on-error "$2"' sh $restoreName $containerPath
 if($LASTEXITCODE -ne 0){throw 'Backup restore verification failed.'}
 'SELECT json_build_object(''products'',(SELECT count(*) FROM ripplers.products),''users'',(SELECT count(*) FROM ripplers.users),''orders'',(SELECT count(*) FROM ripplers.customer_orders));' | docker compose exec -T postgres sh -c 'psql -U "$POSTGRES_USER" -d "$1" -X -A -t -v ON_ERROR_STOP=1' sh $restoreName
 if($LASTEXITCODE -ne 0){throw 'Restored database verification failed.'}
 $hash=(Get-FileHash -LiteralPath $backupPath -Algorithm SHA256).Hash.ToLowerInvariant()
 [pscustomobject]@{path=$backupPath;sha256=$hash;bytes=(Get-Item -LiteralPath $backupPath).Length;restoredSuccessfully=$true;database='ripplers'} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $backupRoot 'latest-verified.json') -Encoding UTF8
 Write-Output ('Verified recoverable backup: '+$backupPath)
}finally{
 if($created -and $restoreName -match '^ripplers_restore_[a-f0-9]{32}$'){
  'DROP DATABASE "'+$restoreName+'";' | docker compose exec -T postgres sh -c 'psql -U "$POSTGRES_USER" -d postgres -v ON_ERROR_STOP=1' | Out-Null
  if($LASTEXITCODE -ne 0){Write-Warning 'Disposable recovery database cleanup requires attention.'}
 }
}
