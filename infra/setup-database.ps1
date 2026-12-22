<#
.SYNOPSIS
  Creates the tables and staff logins in the Azure database, and lets the website use it.
  Run it once after creating the resources, signed in (az login) as the database administrator.
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File infra/setup-database.ps1 -Name my-hospital -Admins asha,ravi
#>
param(
    [Parameter(Mandatory)] [ValidatePattern('^[a-zA-Z0-9-]{3,40}$')] [string] $Name,
    [string[]] $Admins = @(),
    [string] $ResourceGroup = "$Name-rg"
)
$ErrorActionPreference = 'Stop'
$env:AZURE_TOKEN_CREDENTIALS = 'AzureCliCredential' # use the az login account, nothing else on this computer
$Admins = @($Admins | ForEach-Object { $_ -split ',' } | Where-Object { $_ }) # -File passes a list as one text
$project = Join-Path $PSScriptRoot '../src/api'
$server = "$Name-sql"
$rule = 'setup-from-my-computer'
$address = "$server.database.windows.net"

function Assert-Success([string] $what) { if ($LASTEXITCODE -ne 0) { throw "$what failed." } }

$ip = (Invoke-RestMethod 'https://api.ipify.org').Trim()
Write-Host "Allowing this computer ($ip) to reach the database during setup..."
az sql server firewall-rule create -g $ResourceGroup -s $server -n $rule --start-ip-address $ip --end-ip-address $ip --output none
Assert-Success 'Opening the firewall'
try {
    Write-Host 'Giving the website access to the database...'
    $token = az account get-access-token --resource 'https://database.windows.net/' --query accessToken --output tsv
    Assert-Success 'Signing in to the database'
    $connection = New-Object System.Data.SqlClient.SqlConnection "Server=$address;Database=DoctorAppointment;Encrypt=True;Connect Timeout=60"
    $connection.AccessToken = $token
    try {
        $connection.Open()
        $command = $connection.CreateCommand()
        $command.CommandText = @"
IF DATABASE_PRINCIPAL_ID(N'$Name') IS NULL CREATE USER [$Name] FROM EXTERNAL PROVIDER;
ALTER ROLE db_datareader ADD MEMBER [$Name];
ALTER ROLE db_datawriter ADD MEMBER [$Name];
ALTER ROLE db_ddladmin ADD MEMBER [$Name];
"@
        [void] $command.ExecuteNonQuery()
    }
    finally { $connection.Dispose() }

    foreach ($admin in $Admins) {
        # This also creates the tables. The password is typed by you and only its hash is stored.
        dotnet run --project $project -- add-admin $admin "--ConnectionStrings:Default=Server=$address;Database=DoctorAppointment;Authentication=Active Directory Default;Encrypt=True"
        Assert-Success "Adding $admin"
    }
}
finally {
    Write-Host 'Closing the database to this computer again...'
    az sql server firewall-rule delete -g $ResourceGroup -s $server -n $rule --output none
    if ($LASTEXITCODE -ne 0) { Write-Warning "Remove the firewall rule '$rule' yourself in the Azure portal." }
}
Write-Host 'Done.'
