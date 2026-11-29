<div align="center">

# ☁️ BnEshop · Infraestrutura na AWS

**Terraform · CloudFront · EC2 Graviton · RDS · SNS/SQS · Cloudflare Tunnel · GitHub Actions**

[![Demo ao vivo](https://img.shields.io/badge/Demo_ao_vivo-bneshop.rascunhando.dev-FF9900?style=for-the-badge&logo=googlechrome&logoColor=white)](https://bneshop.rascunhando.dev)
[![Terraform](https://img.shields.io/badge/Terraform-%E2%89%A51.11-844FBA?style=for-the-badge&logo=terraform&logoColor=white)](terraform)
[![Voltar](https://img.shields.io/badge/README-principal-24292f?style=for-the-badge&logo=github&logoColor=white)](../README.md)

</div>

Este documento explica **como** e **por que** a infraestrutura do BnEshop foi montada assim. O objetivo era um ambiente real na AWS, seguro por padrão, totalmente reproduzível com Terraform e barato: **~US$ 14/mês**.

| Princípio | Na prática |
|---|---|
| **Uma origem só** | O CloudFront entrega SPA, API e imagens no mesmo domínio. Não há CORS |
| **Nada exposto** | O Security Group da EC2 tem 0 regras de entrada. A API chega por túnel e a administração é por SSM |
| **Tudo como código** | 14 módulos Terraform, incluindo DNS e túnel na Cloudflare |
| **Artefato imutável** | O que roda é a imagem que o CI construiu, com tag igual ao SHA do commit |
| **Custo é requisito** | Agenda de liga/desliga, disjuntor de orçamento e escolhas que evitam NAT e IP fixo |

---

## 🗺️ Caminho de uma requisição

Uma chamada de API (`GET /api/catalog/product`) percorre este caminho:

```mermaid
sequenceDiagram
    autonumber
    participant B as Navegador
    participant CF as CloudFront
    participant CFL as Cloudflare
    participant CD as cloudflared
    participant T as Traefik
    participant O as Ocelot + serviço

    B->>CF: GET /api/catalog/product
    CF->>CFL: HTTPS + header X-Origin-Verify
    CFL->>CD: pelo túnel que a EC2 abriu
    CD->>T: http://traefik:80 (rede edge)
    T->>T: confere PathPrefix /api e o header secreto
    T->>O: encaminha (rede backend)
    O-->>B: JSON, sem cache (TTL 0)
```

As páginas e as imagens nem chegam à EC2: o CloudFront busca direto no S3 (OAC, requisição assinada com SigV4).

| Behavior | Origem | Cache | Por quê |
|---|---|---|---|
| `/` (default) | S3 da SPA via **OAC** + [`spa-rewrite.js`](terraform/modules/edge/functions/spa-rewrite.js) | `CachingOptimized` | O fallback da SPA fica **só** neste behavior. Um *custom error response* valeria para a distribuição inteira e transformaria 404 da API em HTML 200 |
| `/media/*` | S3 do catálogo via **OAC** + [`media-strip-prefix.js`](terraform/modules/edge/functions/media-strip-prefix.js) | `CachingOptimized` | O banco guarda só a chave do objeto, e a URL base fica no front |
| `/api/*` | Cloudflare Tunnel (HTTPS) | Policy própria com TTL 0 e `Authorization` na cache key | O `Authorization` só é repassado se estiver na key. A `CachingDisabled` gerenciada não aceita headers |

> [!TIP]
> **Por que o hostname de origem é de primeiro nível** (`<app>-origin.<domínio>`, e não `origin.<app>.<domínio>`)? O certificado gratuito da Cloudflare cobre só `*.<domínio>`. Como o CloudFront conecta por **HTTPS** e valida o certificado, o nome precisa caber no curinga.

---

## 🔒 Rede

```mermaid
flowchart TB
    NET(["🌍 Internet"])

    subgraph VPC["VPC 10.0.0.0/16 · us-east-2"]
        subgraph PUB["Sub-rede pública · 10.0.1.0/24"]
            EC2["🖥️ EC2 t4g.small<br/>IPv4 público efêmero, usado só para saída<br/>SG ec2: 0 regras de entrada"]
        end
        subgraph PRIV["Sub-redes privadas · 10.0.11.0/24 e 10.0.12.0/24 · 2 AZs"]
            RDS[("🐘 RDS PostgreSQL db.t4g.micro<br/>SG rds: 5432 aceito só do SG ec2")]
        end
    end

    EC2 -->|"5432 · SSL"| RDS
    EC2 -->|"saída 443: Cloudflare, ECR, SSM, SNS/SQS, S3, Efí"| NET

    classDef compute fill:#FF9900,stroke:#232F3E,color:#111
    classDef data fill:#336791,stroke:#1d3d57,color:#fff
    classDef ext fill:#3b4252,stroke:#111,color:#fff
    class EC2 compute
    class RDS data
    class NET ext
```

- **Sem NAT Gateway (~US$ 32/mês).** A EC2 fica na sub-rede pública com IPv4 efêmero, mas **nada** entra: o SG não tem regra de entrada, e o túnel e o agente SSM são conexões de **saída**.
- **Sem Elastic IP.** O IPv4 efêmero só é cobrado com a instância ligada. O EIP seria cobrado 24/7 (US$ 3,65/mês).
- **Duas sub-redes privadas** porque o RDS exige um *DB subnet group* em pelo menos 2 AZs, mesmo sendo Single-AZ.

Dentro da EC2, o Docker Compose separa duas redes: `edge` (cloudflared, Traefik e gateway) e `backend` (gateway e serviços). Os serviços **não** estão na rede `edge`. As portas administrativas ficam presas ao `127.0.0.1` da instância ([`docker-compose.staging.yml`](../docker-compose.staging.yml)).

---

## 🧱 Módulos Terraform

```text
infra/terraform/
├── bootstrap/                 # bucket S3 do remote state (versionado, criptografado, lock nativo)
├── environments/staging/      # composição dos módulos + Parameter Store
└── modules/                   # 14 módulos reutilizáveis
```

| Módulo | O que cria | Destaque |
|---|---|---|
| [`budget`](terraform/modules/budget) | AWS Budget de US$ 16/mês | Mede o **custo bruto** (`include_credit = false`). Com os créditos incluídos, nenhum alerta dispararia |
| [`network`](terraform/modules/network) | VPC, sub-rede pública e sub-redes privadas | AZs **descobertas** por data source, sem nada escrito à mão |
| [`storage`](terraform/modules/storage) | Buckets S3 do catálogo e privado | Bloqueio de acesso público, com leitura só via OAC |
| [`ecr`](terraform/modules/ecr) | Um repositório por serviço | Tags `IMMUTABLE`, scan on push e lifecycle de 2 imagens (cabe nos 500 MB grátis) |
| [`security`](terraform/modules/security) | SGs e a role da EC2 | Menor privilégio: Parameter Store só do próprio prefixo, S3 só dos buckets do projeto |
| [`database`](terraform/modules/database) | RDS PostgreSQL | Senha master **write-only** (`password_wo`), fora do state. Backup e manutenção dentro do horário em que o banco fica ligado |
| [`compute`](terraform/modules/compute) | EC2 Graviton | IMDSv2 obrigatório, EBS criptografado, `cpu_credits = standard` e swap de 2 GiB (cinco runtimes .NET em 2 GiB de RAM) |
| [`edge`](terraform/modules/edge) | CloudFront, OAC, Functions e bucket da SPA | Três behaviors, header `X-Origin-Verify` e timeouts curtos para a origem offline |
| [`custom-domain`](terraform/modules/custom-domain) | Certificado ACM e CNAMEs na Cloudflare | ACM em **us-east-1** (exigência do CloudFront), validado por DNS |
| [`tunnel`](terraform/modules/tunnel) | Cloudflare Tunnel | Regras de ingress **versionadas** no Terraform e catch-all 404 |
| [`cicd`](terraform/modules/cicd) | Identidades do GitHub Actions | Uma por repositório: o backend publica imagens e o frontend publica a SPA |
| [`power-schedule`](terraform/modules/power-schedule) | 4 schedules do EventBridge Scheduler | *Universal targets*: chama a API da AWS direto, **sem Lambda** |
| [`cost-guard`](terraform/modules/cost-guard) | Budget Actions | Em 100% do orçamento, para a EC2 e o RDS e **nega o religamento** |
| [`observability`](terraform/modules/observability) | 6 alarmes CloudWatch + SNS | **Auto-recover** da EC2, créditos de CPU, storage e CPU do RDS |

---

## 🚀 Pipeline de deploy

```mermaid
sequenceDiagram
    autonumber
    participant GH as GitHub Actions
    participant ECR
    participant S3 as S3 privado
    participant SSM as SSM Run Command
    participant EC2 as EC2 · deploy.sh
    participant PS as Parameter Store

    opt fora do horário
        GH->>GH: power.sh start (RDS, depois EC2, depois agente SSM)
    end
    GH->>ECR: push bnshop/serviço:sha (ARM64, cross-compile)
    GH->>S3: deploy/sha/ (compose + scripts)
    GH->>SSM: SendCommand (AWS-RunShellScript)
    SSM->>EC2: s3 cp + deploy.sh sha
    EC2->>PS: GetParameters (config + segredos)
    EC2->>EC2: env file em tmpfs (/run/bnshop)
    EC2->>ECR: pull das imagens do sha
    EC2->>EC2: compose run --migrate, um serviço por vez
    EC2->>EC2: compose up -d
    EC2->>EC2: health check no loopback e cloudflared conectado
    EC2-->>GH: sucesso, release registrada
    opt estava desligado antes
        GH->>GH: power.sh stop
    end
```

- **Por que SSM Run Command e não SSH?** Não existe porta 22 nem chave SSH para vazar. O agente SSM abre uma conexão de saída, e cada comando fica auditado.
- **Por que cross-compile?** O SDK do .NET roda nativo (x64) no runner e só o runtime final é ARM64 (`FROM --platform=$BUILDPLATFORM` + `dotnet publish -a $TARGETARCH`). É muito mais rápido que emular o build inteiro com QEMU.
- **Rollback:** executar o `deploy.sh` de novo com o SHA anterior (fica registrado em `/opt/bnshop/previous`). As migrations **não** são revertidas, por isso seguem o padrão *expand/contract*.
- **O health check valida o túnel.** Sem conexão registrada na Cloudflare, o site responde 530 mesmo com as APIs saudáveis. Por isso o deploy só passa com o `cloudflared` conectado.

Arquivos: [`deploy-staging.yml`](../.github/workflows/deploy-staging.yml) · [`deploy.sh`](../deploy/staging/deploy.sh) · [`power.sh`](../deploy/staging/power.sh)

---

## 🔐 Segredos

```mermaid
flowchart LR
    DEV["👨‍💻 Set-StagingSecrets.ps1<br/>máquina local"] -->|"PutParameter · SecureString"| PS[("🔐 SSM Parameter Store<br/>/bnshop/staging/secrets/*")]
    TF["🧱 Terraform"] -->|"config/* · String"| PS
    PS -->|"GetParameters · role da EC2"| SH["⚙️ deploy.sh"]
    SH -->|"escreve"| TMP["📄 /run/bnshop/staging.env<br/>tmpfs: nunca toca o disco"]
    TMP --> DC["🐳 docker compose"]
    SH -.->|"trap EXIT apaga"| TMP

    classDef aws fill:#FF9900,stroke:#232F3E,color:#111
    class PS aws
```

| Segredo | Onde vive | Passa pelo Terraform state? |
|---|---|---|
| Senhas dos bancos e chave JWT | SSM `SecureString`, gravadas pelo [`Set-StagingSecrets.ps1`](scripts/Set-StagingSecrets.ps1) | ❌ Não |
| Senha master do RDS | Variável `ephemeral` + `password_wo` | ❌ Não (*write-only*) |
| `X-Origin-Verify` | SSM `SecureString` | ⚠️ Sim, de forma **consciente**: precisa estar na configuração do CloudFront |
| Token do `cloudflared` | SSM `SecureString` | ⚠️ Sim (vem de um data source), mas ele só permite **rodar** este túnel |
| Access keys do CI | GitHub Secrets, criadas pelo [`New-GitHubDeployKey.ps1`](scripts/New-GitHubDeployKey.ps1) | ❌ Não (entregues pela área de transferência) |

---

## 💰 Custos e agenda

| Schedule (America/Sao_Paulo) | Cron | Ação |
|---|---|---|
| RDS liga | `cron(40 7 ? * MON-FRI *)` | `rds:startDBInstance`. O RDS leva de 5 a 10 min até ficar `available` |
| EC2 liga | `cron(0 8 ? * MON-FRI *)` | `ec2:startInstances`. Os containers sobem sozinhos (`restart: unless-stopped`) |
| EC2 desliga | `cron(0 20,23 * * ? *)` | **Todo dia**: é a rede de segurança para quem ligou manualmente |
| RDS desliga | `cron(10 20,23 * * ? *)` | Banco por último, depois que a aplicação parou de abrir conexões |

| | US$ |
|---|---:|
| Fixo (RDS 20 GB, EBS 16 GB, S3, ECR, CloudWatch) | ~4,08/mês |
| Tudo ligado (EC2 + RDS + IPv4) | ~0,038/hora |
| **Dias úteis, 8h–20h** | **~14/mês** |
| 24/7, para comparação | ~32/mês |

### Três camadas contra surpresas na fatura

```mermaid
flowchart TD
    A["🛡️ Plano gratuito da AWS com créditos<br/>+ SCPs gerenciadas pela AWS"] --> B
    B["📧 Budget US$ 16/mês, custo bruto<br/>alertas: previsão acima de 100% e real acima de 90%"] --> C
    C{"🧯 Gasto real atingiu 100%?"} -->|sim| D["⏹️ Budget Actions<br/>STOP EC2 e STOP RDS"]
    C -->|sim| E["🚫 Política IAM nega Start*<br/>ao Scheduler e ao CI"]
    D --> F["🔄 Dia 1: a AWS desfaz a ação<br/>e a agenda religa tudo"]
    E --> F

    classDef stop fill:#cf222e,stroke:#82071e,color:#fff
    classDef ok fill:#2ea44f,stroke:#1b6b30,color:#fff
    class D,E stop
    class F ok
```

**Por que um limite mensal e não total?** US$ 16 × 6 meses = US$ 96, dentro dos créditos. Garantindo cada mês, o total nunca estoura, e o ambiente volta sozinho no mês seguinte.

---

## 🧭 Restrições reais que moldaram o desenho

A conta foi criada na **nova experiência da AWS**, em que projetos têm SCPs gerenciadas pela própria AWS. Três consequências práticas:

| Restrição | Efeito | Solução |
|---|---|---|
| Recursos regionais só na região do projeto | Tudo fica em **us-east-2**, inclusive o state | `var.aws_region` com default `us-east-2` e AZs derivadas |
| Em us-east-1 só serviços globais (ACM, CloudFront, IAM…) | O certificado do CloudFront precisa estar em us-east-1 | Provider com alias `aws.us_east_1` **só** para o ACM |
| `iam:*Provider*` negado | Não dá para criar o OIDC do GitHub | Usuário IAM de máquina por repositório, com rotação mensal da chave (ADR-015). As políticas do OIDC continuam prontas para quando der |

> [!IMPORTANT]
> **Lição:** um "substituir tudo" de `us-east-1` por `us-east-2` quebraria o certificado do CloudFront. Há dois tipos de região no código: a **do projeto**, que segue a variável, e a **fixa de um serviço global**.

---

## 🛠️ Operação

### Provisionar do zero

1. **Ferramentas:** Terraform ≥ 1.11, AWS CLI v2 (`aws login`) e o Session Manager plugin.
2. **Remote state (uma vez):** `terraform apply` em [`terraform/bootstrap`](terraform/bootstrap).
3. **Ambiente:**

   ```powershell
   Set-Location infra\terraform\environments\staging
   Copy-Item terraform.tfvars.example terraform.tfvars   # preencha (nunca é commitado)
   Copy-Item backend.hcl.example backend.hcl
   $env:TF_VAR_db_master_password = '<senha-forte>'      # write-only, não vai ao state
   # e CLOUDFLARE_API_TOKEN no ambiente (token restrito a DNS e Tunnel desta zona)
   terraform init -backend-config=backend.hcl
   terraform plan -out tfplan
   terraform apply tfplan
   ```

4. **Segredos e bancos:** o [`Set-StagingSecrets.ps1`](scripts/Set-StagingSecrets.ps1) grava as senhas no SSM. O [`bootstrap-db.sh`](../deploy/staging/bootstrap-db.sh) cria um database e um usuário por serviço.
5. **CI/CD:** o [`New-GitHubDeployKey.ps1`](scripts/New-GitHubDeployKey.ps1) gera as chaves dos dois repositórios. O primeiro push na `master` publica o backend.

### Ligar e desligar fora do horário

Use o workflow **Power staging** (*Actions → Power staging → Run workflow*), com as ações `start`, `stop` ou `status`. Ele também funciona pelo app do GitHub no celular. O script respeita a ordem certa: no `start`, RDS → EC2 → agente SSM online; no `stop`, EC2 → RDS.

### Swagger em staging, sem abrir porta

As portas administrativas ficam presas ao loopback da EC2. Para acessá-las, abra um túnel de porta pelo SSM:

```powershell
.\infra\tools\Open-StagingSwagger.ps1 -InstanceId i-0123456789abcdef0 -Service catalog
# depois acesse http://localhost:18989/swagger
```

| Serviço | Porta (local = remota) |
|---|---:|
| Gateway | 18080 |
| Auth | 18235 |
| Cart | 18087 |
| Catalog | 18989 |
| Order | 18888 |

Requisitos: AWS CLI, Session Manager plugin e permissão `ssm:StartSession`. **Nenhuma** porta é aberta no Security Group.

---

## 📚 Referências

- [Amazon CloudFront: Origin Access Control](https://docs.aws.amazon.com/AmazonCloudFront/latest/DeveloperGuide/private-content-restricting-access-to-s3.html)
- [CloudFront Functions](https://docs.aws.amazon.com/AmazonCloudFront/latest/DeveloperGuide/cloudfront-functions.html)
- [EventBridge Scheduler: universal targets](https://docs.aws.amazon.com/scheduler/latest/UserGuide/managing-targets-universal.html)
- [AWS Budgets Actions](https://docs.aws.amazon.com/cost-management/latest/userguide/budgets-controls.html)
- [SSM Run Command](https://docs.aws.amazon.com/systems-manager/latest/userguide/run-command.html)
- [Cloudflare Tunnel](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/)
- [Terraform: argumentos write-only](https://developer.hashicorp.com/terraform/language/manage-sensitive-data/write-only)
- [SCPs e RCPs dos projetos da nova experiência da AWS](https://docs.aws.amazon.com/accounts/latest/reference/scps-and-rcps-for-projects.html)

<div align="center">

[⬅️ Voltar ao README principal](../README.md)

</div>
