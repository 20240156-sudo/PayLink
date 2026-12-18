
$ErrorActionPreference = 'Stop'

$values = @{}

Get-Content '.env' | ForEach-Object {
    if ($_ -match '^\s*([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*)\s*$') {
        $name = $matches[1]
        $value = $matches[2].Trim().Trim('"').Trim("'")
        $values[$name] = $value
    }
}

foreach ($name in @('POSTGRES_DB', 'POSTGRES_USER', 'POSTGRES_PASSWORD')) {
    if ([string]::IsNullOrWhiteSpace($values[$name])) {
        throw "Missing $name in .env"
    }
}

$env:ConnectionStrings__Default = "Host=localhost;Port=5434;Database=$($values['POSTGRES_DB']);Username=$($values['POSTGRES_USER']);Password=$($values['POSTGRES_PASSWORD'])"

dotnet ef database update --project PayLink.API --startup-project PayLink.API --context PaymentCoreDbContext

if ($LASTEXITCODE -ne 0) {
    throw 'Migration failed. Check the EF output above.'
}

Write-Host 'Payment Core migration completed successfully.'
