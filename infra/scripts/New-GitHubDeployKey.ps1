<#
.SYNOPSIS
  Gera (ou rotaciona) a access key de um usuario IAM do GitHub Actions e
  entrega os valores pela area de transferencia, um de cada vez.

.DESCRIPTION
  Por que um script e nao o Terraform: um aws_iam_access_key guardaria o
  segredo no state. Aqui o segredo vai da resposta da API direto para a area
  de transferencia: nao aparece na tela, nao vai para disco nem para o state.

  Fluxo:
    1. Cria a chave nova (o IAM permite no maximo 2 por usuario).
    2. Copia o AWS_ACCESS_KEY_ID -> voce cola no secret do GitHub -> Enter.
    3. Copia o AWS_SECRET_ACCESS_KEY -> voce cola no secret do GitHub -> Enter.
    4. Limpa a area de transferencia e oferece apagar as chaves antigas
       (rotacao: so apague depois de confirmar que o GitHub ja usa a nova).

  Onde colar: no repositorio do GitHub, Settings > Secrets and variables >
  Actions > Secrets > New repository secret.
    - usuario *-gha-backend  -> repositorio do backend (BomNegocio_v2)
    - usuario *-gha-frontend -> repositorio do frontend (bnEshop-ecommerce)

  Pre-requisito: "aws login --profile bnshop" e $env:AWS_PROFILE = "bnshop".
  Se o historico da area de transferencia do Windows (Win+V) estiver ligado,
  limpe-o no fim ("Limpar tudo").

.EXAMPLE
  .\New-GitHubDeployKey.ps1 -UserName (terraform output -raw github_backend_user)
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $UserName
)

$ErrorActionPreference = 'Stop'

function Invoke-Aws {
    $out = & aws @args --output json
    if ($LASTEXITCODE -ne 0) { throw "Falha: aws $($args -join ' ')" }
    if ($out) { return ($out | Out-String | ConvertFrom-Json) }
}

$existing = @((Invoke-Aws iam list-access-keys --user-name $UserName).AccessKeyMetadata)
if ($existing.Count -ge 2) {
    throw "O usuario $UserName ja tem 2 chaves (limite do IAM). Apague uma antes: aws iam delete-access-key --user-name $UserName --access-key-id <ID>"
}

$key = (Invoke-Aws iam create-access-key --user-name $UserName).AccessKey
Write-Host "Chave criada: $($key.AccessKeyId) (o ID nao e segredo)"
Write-Host ''

try {
    Set-Clipboard -Value $key.AccessKeyId
    Read-Host '1/2 AWS_ACCESS_KEY_ID copiado. Cole no secret AWS_ACCESS_KEY_ID do GitHub e tecle Enter' | Out-Null

    Set-Clipboard -Value $key.SecretAccessKey
    Read-Host '2/2 AWS_SECRET_ACCESS_KEY copiado. Cole no secret AWS_SECRET_ACCESS_KEY do GitHub e tecle Enter' | Out-Null
}
finally {
    Set-Clipboard -Value ' '
    $key = $null
    Write-Host 'Area de transferencia limpa.'
}

if ($existing.Count -gt 0) {
    Write-Host ''
    Write-Host "Chaves antigas: $(($existing | ForEach-Object AccessKeyId) -join ', ')"
    $answer = Read-Host 'Apagar as chaves antigas agora? So responda s depois de um workflow rodar com a chave nova [s/N]'
    if ($answer -eq 's') {
        foreach ($old in $existing) {
            Invoke-Aws iam delete-access-key --user-name $UserName --access-key-id $old.AccessKeyId | Out-Null
            Write-Host "- apagada $($old.AccessKeyId)"
        }
    }
    else {
        Write-Host "Mantidas. Para apagar depois: aws iam delete-access-key --user-name $UserName --access-key-id <ID>"
    }
}
