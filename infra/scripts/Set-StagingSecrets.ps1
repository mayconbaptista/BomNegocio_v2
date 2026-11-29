<#
.SYNOPSIS
  Grava os segredos do staging no SSM Parameter Store (SecureString, tier
  Standard, chave AWS-managed alias/aws/ssm = sem custo mensal).

.DESCRIPTION
  Os segredos sao gerados e gravados FORA do Terraform de proposito: tudo que
  passa pelo Terraform termina no state em texto plano. Parametros existentes
  sao preservados, a menos que -Rotate seja informado.

  Pre-requisito: AWS CLI v2 >= 2.32 autenticado no projeto com
  "aws login --profile bnshop" e $env:AWS_PROFILE = "bnshop" (credenciais
  temporarias; sem access keys).

.EXAMPLE
  .\Set-StagingSecrets.ps1
  .\Set-StagingSecrets.ps1 -EfiCertificatePassword (Read-Host -AsSecureString)
  .\Set-StagingSecrets.ps1 -Rotate auth-signing-key
#>
[CmdletBinding()]
param(
    [string] $Prefix = '/bnshop/staging/secrets',
    [string] $Region = 'us-east-2', # regiao do projeto AWS (a SCP nega as demais)
    [securestring] $EfiCertificatePassword,
    [string[]] $Rotate = @()
)

$ErrorActionPreference = 'Stop'

function New-RandomSecret([int] $Length) {
    # Somente alfanumericos: entram em connection strings sem escaping.
    $chars = [char[]]'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789'
    $bytes = New-Object byte[] $Length
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    -join ($bytes | ForEach-Object { $chars[$_ % $chars.Length] })
}

function Test-Parameter([string] $Name) {
    # Windows PowerShell 5.1: com ErrorActionPreference=Stop, o stderr de um
    # executavel nativo vira erro terminante mesmo com 2>$null. Aqui o
    # "ParameterNotFound" e o caso esperado, entao relaxa so nesta funcao.
    $ErrorActionPreference = 'Continue'
    aws ssm get-parameter --region $Region --name $Name --query Parameter.Name --output text 2>$null | Out-Null
    return ($LASTEXITCODE -eq 0)
}

function Set-Secret([string] $Key, [string] $Value) {
    $name = "$Prefix/$Key"
    $exists = Test-Parameter $name
    if ($exists -and ($Rotate -notcontains $Key)) {
        Write-Host "= $name (existente, mantido)"
        return
    }
    aws ssm put-parameter --region $Region --name $name --type SecureString `
        --tier Standard --value $Value --overwrite | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Falha ao gravar $name" }
    Write-Host "+ $name"
}

Set-Secret 'auth-signing-key' (New-RandomSecret 64)
foreach ($svc in 'auth', 'cart', 'catalog', 'order') {
    Set-Secret "$svc-db-password" (New-RandomSecret 32)
}

if ($EfiCertificatePassword) {
    $plain = [System.Net.NetworkCredential]::new('', $EfiCertificatePassword).Password
    Set-Secret 'efi-certificate-password' $plain
}

Write-Host ''
Write-Host 'Pronto. Rotacionar senha de banco exige rodar bootstrap-db.sh de novo.'
