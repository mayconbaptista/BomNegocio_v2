<div align="center">

<img src="docs/assets/bneshop-logo.svg" alt="BnEshop" width="300">

# BnEshop · E-commerce em microsserviços

**.NET 8 · Angular 19 · AWS · Terraform · Docker · Event-driven**

Um e-commerce completo, com microsserviços, mensageria e pagamento Pix, publicado na AWS com infraestrutura 100% como código, CI/CD e **nenhuma porta de entrada aberta**, por **~US$ 14/mês**.

[![Demo ao vivo](https://img.shields.io/badge/Demo_ao_vivo-bneshop.rascunhando.dev-FF9900?style=for-the-badge&logo=googlechrome&logoColor=white)](https://bneshop.rascunhando.dev)
[![Frontend](https://img.shields.io/badge/Frontend-Angular_19-DD0031?style=for-the-badge&logo=angular&logoColor=white)](https://github.com/mayconbaptista/bnEshop-ecommerce)
[![Infra](https://img.shields.io/badge/Infra-Terraform-844FBA?style=for-the-badge&logo=terraform&logoColor=white)](infra/README.md)
[![LinkedIn](https://img.shields.io/badge/LinkedIn-Maycon-0A66C2?style=for-the-badge&logo=linkedin&logoColor=white)](https://www.linkedin.com/in/maycon-douglas-santos-0a55b018b/)

[![Deploy staging](https://github.com/mayconbaptista/BomNegocio_v2/actions/workflows/deploy-staging.yml/badge.svg?branch=master)](https://github.com/mayconbaptista/BomNegocio_v2/actions/workflows/deploy-staging.yml)
[![CI Catalog](https://github.com/mayconbaptista/BomNegocio_v2/actions/workflows/CI-Catalog.yml/badge.svg?branch=master)](https://github.com/mayconbaptista/BomNegocio_v2/actions/workflows/CI-Catalog.yml)
[![CI Cart](https://github.com/mayconbaptista/BomNegocio_v2/actions/workflows/CI-Cart.yml/badge.svg?branch=master)](https://github.com/mayconbaptista/BomNegocio_v2/actions/workflows/CI-Cart.yml)
![.NET 8](https://img.shields.io/badge/.NET-8-512BD4?logo=dotnet&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1?logo=postgresql&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)
![Cloudflare](https://img.shields.io/badge/Cloudflare-Tunnel-F38020?logo=cloudflare&logoColor=white)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE.txt)

[Arquitetura](#arquitetura) · [Microsserviços](#microsservicos) · [Fluxo do pedido](#fluxo-do-pedido) · [CI/CD](#cicd) · [FinOps](#finops) · [Segurança](#seguranca) · [Decisões](#decisoes) · [Rodar local](#rodar-local)

</div>

> [!NOTE]
> **O backend da demo fica ligado em dias úteis, das 8h às 20h (horário de Brasília).** Esse horário faz parte da estratégia de custo (veja [FinOps](#finops)). Fora dele, a loja abre normalmente e mostra um aviso no lugar dos dados.

<details>
<summary>🇺🇸 <b>English summary</b></summary>

<br>

**BnEshop** is a microservices e-commerce built with **.NET 8** and **Angular 19** and deployed to **AWS** with **Terraform**.

- **Services:** five services behind an **Ocelot** gateway (Auth, Catalog, Cart, Order).
- **Communication:** **gRPC streaming** for synchronous calls and **MassTransit over SNS/SQS** for integration events.
- **Domain:** Order uses **DDD + Clean Architecture**, with value objects, domain events dispatched by an EF Core interceptor, and Pix payments through mTLS + OAuth2.
- **Infrastructure:** CloudFront serves the SPA, the API and the images from a **single origin** (no CORS). The API reaches a Graviton EC2 through a **Cloudflare Tunnel**, so the instance has **zero inbound ports** and no SSH. Deploys use **SSM Run Command**.
- **Delivery and cost:** immutable ARM64 images are tagged with the git SHA. An EventBridge schedule and an automatic **budget circuit breaker** keep the bill at **~US$ 14/month**.

</details>

---

## ✨ Destaques

| | |
|---|---|
| 🧩 **Microsserviços de verdade** | Cinco serviços independentes, cada um com o próprio banco. A comunicação síncrona usa **gRPC (streaming bidirecional)** e a assíncrona usa **eventos (MassTransit + SNS/SQS)** |
| 🏛️ **Arquitetura proporcional ao problema** | **DDD + Clean Architecture** no Order, onde a regra de negócio pesa. **Minimal APIs (Carter) + CQRS** onde o domínio é simples |
| ☁️ **AWS de ponta a ponta** | CloudFront, S3, EC2 Graviton, RDS, SNS/SQS, ECR, SSM, EventBridge Scheduler, Budgets e CloudWatch, tudo descrito em **14 módulos Terraform** |
| 🔒 **Zero portas abertas** | A API chega à EC2 por um **Cloudflare Tunnel** (conexão de saída). O Security Group não tem nenhuma regra de entrada e o acesso administrativo é por **SSM**, sem SSH |
| 🚀 **CI/CD com artefato imutável** | Imagens ARM64 com tag igual ao commit, migrations rodando como job antes da troca dos containers e health check que valida o túnel |
| 💰 **FinOps desde o dia 1** | Agenda de liga/desliga sem Lambda e um disjuntor de custo automático. A demo custa **~US$ 14/mês** |

<div align="center">

| 5 serviços .NET | 14 módulos Terraform | 0 portas de entrada | ~US$ 14/mês | 15 decisões documentadas (ADRs) |
|:---:|:---:|:---:|:---:|:---:|

</div>

<!-- Coloque aqui um print ou GIF da loja (ex.: docs/assets/home.png) depois do ensaio:
<p align="center"><img src="docs/assets/home.png" alt="Home do BnEshop" width="85%"></p>
-->

---

<a id="arquitetura"></a>

## 🗺️ Arquitetura na AWS

Uma única distribuição **CloudFront** serve a SPA, a API e as imagens no **mesmo domínio**. Isso elimina o CORS e o preflight `OPTIONS`, e deixa um único ponto de TLS. A API não tem IP fixo nem porta aberta: quem abre o túnel é o `cloudflared`, de **dentro** da EC2.

```mermaid
flowchart TB
    U(["👤 Visitante"]) -->|HTTPS| DNS["🌐 Cloudflare DNS"]
    DNS --> CF["⚡ Amazon CloudFront<br/>ACM · TLS 1.2 · HSTS"]

    CF -->|"/"| S3SPA
    CF -->|"/media/*"| S3IMG
    CF -->|"/api/* + X-Origin-Verify"| TUN["🛡️ Cloudflare Tunnel"]

    subgraph AWS["☁️ AWS · us-east-2"]
        S3SPA[("🪣 S3 · SPA")]
        S3IMG[("🪣 S3 · imagens")]
        subgraph EC2["🖥️ EC2 Graviton · 0 portas de entrada"]
            CFD["cloudflared"] --> TRK["Traefik"] --> GW["Ocelot"]
            GW --> AUTH["🔑 Auth"]
            GW --> CART["🛒 Cart"]
            GW --> CAT["📦 Catalog"]
            GW --> ORD["📜 Order"]
        end
        RDS[("🐘 RDS PostgreSQL<br/>sub-redes privadas")]
        MSG{{"📨 SNS + SQS"}}
    end

    TUN ==>|"túnel aberto pela EC2"| CFD
    AUTH & CART & CAT & ORD --> RDS
    CART & CAT & ORD -.->|eventos| MSG
    ORD -->|"Pix · mTLS"| EFI["💳 Efí"]

    classDef aws fill:#FF9900,stroke:#232F3E,color:#111
    classDef cloudflare fill:#F38020,stroke:#8a3d00,color:#fff
    classDef dotnet fill:#512BD4,stroke:#2b1773,color:#fff
    classDef data fill:#336791,stroke:#1d3d57,color:#fff
    classDef proxy fill:#24A1C1,stroke:#0f5566,color:#fff
    classDef ext fill:#3b4252,stroke:#111,color:#fff
    class CF,S3SPA,S3IMG,MSG aws
    class DNS,TUN,CFD cloudflare
    class GW,AUTH,CART,CAT,ORD dotnet
    class TRK proxy
    class RDS data
    class U,EFI ext
```

Também na AWS, fora do caminho da requisição: **ECR** (imagens), **SSM** (segredos e deploy), **EventBridge Scheduler** (agenda), **Budgets** (disjuntor) e **CloudWatch** (alarmes). O Catalog grava as imagens direto no bucket, e o Cart consulta o Catalog por **gRPC**.

| Caminho | Origem | Detalhe |
|---|---|---|
| `/` | S3 da SPA (OAC) | Uma CloudFront Function reescreve os deep links para `index.html`. Assim, um 404 da API **não** vira HTML |
| `/media/*` | S3 do catálogo (OAC) | Outra CloudFront Function remove o prefixo `/media`. Os buckets são privados |
| `/api/*` | Cloudflare Tunnel → Traefik → Ocelot | O CloudFront injeta o header secreto `X-Origin-Verify`. Sem ele, o Traefik responde 404 |

📖 **Mergulho completo na infraestrutura** (rede, módulos Terraform, deploy, agenda, disjuntor e operação): [`infra/README.md`](infra/README.md)

---

<a id="microsservicos"></a>

## 🧩 Microsserviços

| Serviço | Responsabilidade | Estilo | Destaques técnicos |
|---|---|---|---|
| 🚪 **Gateway** · [`Getway.WebApi`](Getway.WebApi) | Porta única `/api/*` | Ocelot | Roteamento por prefixo e `/healthz` com `ShortCircuit()` |
| 🔑 **Auth** · [`Auth.WebApi`](Auth.WebApi) | Cadastro e login | Controllers + ASP.NET Identity | Emissão de **JWT** validado por todos os serviços |
| 📦 **Catalog** · [`Catalog.Api`](Catalog.Api) | Produtos, categorias e imagens | Minimal API (**Carter**) + **CQRS/MediatR** | **Servidor gRPC**, imagens no **S3** e consumo dos eventos de pedido (baixa e reposição de estoque) |
| 🛒 **Cart** · [`Cart.WebApi`](Cart.WebApi) | Carrinho e checkout | Minimal API (**Carter**) + **CQRS** | **Cliente gRPC** com streaming bidirecional (preço e estoque atuais). Publica o `CartCheckoutEvent` |
| 📜 **Order** · [`Order.*`](Order.Domain) | Pedidos e pagamento | **DDD + Clean Architecture** | Value Objects (CPF/CNPJ, SKU, endereço), eventos de domínio e **Pix Efí** com mTLS |
| 🧱 **Building Blocks** | Código compartilhado | Bibliotecas | Abstrações de CQRS, `ProblemDetails`, pipeline behaviors e MassTransit ([long polling de 20 s](BuildInBlocks.Messaging/Extensions/MassTransitExtension.cs)) |

### Order: DDD + Clean Architecture

As dependências apontam **para dentro**. O domínio não conhece o EF Core, o MassTransit nem a Efí.

```mermaid
flowchart LR
    API["🌐 Order.WebApi<br/>Controllers"] --> APP
    INFRA["🔧 Order.Infrastructure<br/>EF Core · Interceptors · Pix Efí"] --> APP
    APP["⚙️ Order.Application<br/>Commands · Queries · Event handlers"] --> DOM
    INFRA --> DOM["💎 Order.Domain<br/>Entidades · Value Objects · Eventos de domínio"]

    classDef domain fill:#2ea44f,stroke:#1b6b30,color:#fff
    classDef app fill:#512BD4,stroke:#2b1773,color:#fff
    classDef outer fill:#3b4252,stroke:#111,color:#fff
    class DOM domain
    class APP app
    class API,INFRA outer
```

- **Invariantes no agregado.** O status do pedido não retrocede ([`OrderEntity`](Order.Domain/Entities/OrderEntity.cs)), e CPF/CNPJ, telefone e SKU são Value Objects autovalidados.
- **Eventos de domínio** são disparados no `SaveChanges` por um interceptor do EF Core ([`DispatchDomainEventsInterceptor`](Order.Infrastructure/Data/Interceptors/DispatchDomainEventsInterceptor.cs)) e viram eventos de integração no barramento.
- **Pix (Efí).** Um `DelegatingHandler` cuida do OAuth2 (com o token em cache) e outro faz a auditoria. O mTLS usa o certificado `.p12`.

---

<a id="fluxo-do-pedido"></a>

## 🔄 Fluxo de um pedido (event-driven)

Os serviços se coordenam por **coreografia**: cada um reage a eventos, sem um orquestrador central. A consistência entre eles é **eventual**.

```mermaid
sequenceDiagram
    autonumber
    actor C as Cliente
    participant CA as Cart
    participant CT as Catalog
    participant BUS as SNS/SQS
    participant OR as Order
    participant EFI as Efí (Pix)

    C->>CA: POST /api/Cart/checkout (JWT, via gateway)
    CA->>CT: gRPC stream GetProducts
    CT-->>CA: preço e estoque atuais
    CA->>BUS: publica CartCheckoutEvent
    BUS->>OR: entrega CartCheckoutEvent
    OR->>EFI: cria cobrança Pix (OAuth2 + mTLS)
    EFI-->>OR: cobrança + QR Code
    OR->>OR: OrderEntity.Create() gera OrderCreateEvent
    OR->>BUS: publica OrderCreatedIntegrationEvent
    BUS->>CT: entrega o evento e o Catalog baixa o estoque
    Note over OR,CT: No cancelamento, OrderCanceledIntegrationEvent faz o Catalog repor o estoque
```

> [!TIP]
> **Por que gRPC no checkout?** O Cart precisa do preço **atual** de N produtos de uma vez. Com um stream bidirecional, é uma conexão HTTP/2 em vez de N chamadas REST, com contrato tipado em [`product.proto`](Catalog.Api/Protos/product.proto).

---

<a id="cicd"></a>

## 🚀 CI/CD

O que roda na AWS é **exatamente** o artefato que o CI construiu: a tag da imagem é o SHA do commit, e as tags no ECR são imutáveis.

```mermaid
flowchart TB
    PR["🔀 Pull Request<br/>CI: restore + build por serviço"] -->|"merge na master"| B["🐳 Build ARM64<br/>cross-compile, sem QEMU"]
    B -->|"tag = git sha"| ECR["📦 ECR<br/>tags imutáveis + scan"]
    B --> S3["🪣 S3 privado<br/>bundle de deploy"]
    ECR --> RC["🛰️ SSM Run Command<br/>sem SSH"]
    S3 --> RC
    RC --> D["🖥️ deploy.sh na EC2<br/>segredos → migrations → compose up"]
    D --> H{"🩺 APIs saudáveis e<br/>túnel conectado?"}
    H -->|sim| OK["✅ release registrada"]
    H -->|não| FAIL["❌ deploy falha<br/>rollback = sha anterior"]

    classDef ok fill:#2ea44f,stroke:#1b6b30,color:#fff
    classDef bad fill:#cf222e,stroke:#82071e,color:#fff
    classDef aws fill:#FF9900,stroke:#232F3E,color:#111
    class OK ok
    class FAIL bad
    class ECR,S3,RC aws
```

- **Migrations como job** ([ADR-003](#decisoes)): `docker compose run --rm <serviço> --migrate`, executadas em sequência **antes** de trocar os containers. Nunca no startup, porque N réplicas disputariam o lock.
- **Deploy fora do horário:** o pipeline liga o RDS e a EC2, publica, valida e **desliga de novo**. Se o ambiente já estava ligado, ele continua ligado.
- **Frontend:** em [outro repositório](https://github.com/mayconbaptista/bnEshop-ecommerce), com o build Angular publicado no S3. Os assets com hash ficam em cache `immutable`, e só o `index.html` é invalidado.

Workflows: [`deploy-staging.yml`](.github/workflows/deploy-staging.yml) · [`power-staging.yml`](.github/workflows/power-staging.yml) · [`CI-Catalog.yml`](.github/workflows/CI-Catalog.yml) · [`CI-Cart.yml`](.github/workflows/CI-Cart.yml)

---

<a id="finops"></a>

## 💰 FinOps: custo sob controle

A demo existe para recrutadores, que abrem o link em horário comercial. Por isso o backend **só liga quando alguém pode estar olhando**.

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Desligado
    Desligado --> Ligado: dias úteis, 7h40 RDS e 8h EC2
    Desligado --> Ligado: Power staging (manual)
    Desligado --> Ligado: deploy fora do horário
    Ligado --> Desligado: 20h e 23h, todo dia
    Ligado --> Desligado: fim do deploy fora do horário
    Ligado --> Bloqueado: gasto real atinge 100% do budget
    Bloqueado --> Desligado: dia 1 do mês seguinte
```

| Item | Custo |
|---|---:|
| Fixo: discos do RDS (20 GB) e da EC2 (16 GB), S3, ECR, CloudWatch | ~US$ 4,08/mês |
| Variável: EC2 t4g.small + RDS db.t4g.micro + IPv4, **só quando ligados** | ~US$ 0,038/hora |
| **Total com o horário comercial** | **~US$ 14/mês** (24/7 seria ~US$ 32) |

**As travas que fazem o número caber no orçamento:**

- 🕗 **Agenda sem Lambda.** O EventBridge Scheduler chama a API da AWS direto (*universal targets*). O RDS liga 20 min antes da EC2.
- 🧯 **Disjuntor automático.** Ao atingir 100% do budget mensal, os Budget Actions **param a EC2 e o RDS** e aplicam uma política que **nega o religamento** até o mês seguinte.
- 🐢 **CPU em modo `standard`.** A instância fica lenta em vez de gerar cobrança de créditos excedentes.
- 📨 **SQS com long polling de 20 s.** Os `ReceiveMessage` vazios caem ~85% e ficam dentro do free tier, sem aumentar a latência.
- 🚫 **Sem NAT Gateway e sem Elastic IP.** O túnel dispensa o IP fixo (US$ 3,65/mês a menos) e a sub-rede pública dispensa o NAT (~US$ 32/mês a menos).

---

<a id="seguranca"></a>

## 🔐 Segurança por design

| Camada | Como |
|---|---|
| **Rede** | O Security Group da EC2 tem **0 regras de entrada**. O RDS fica em sub-redes privadas e aceita conexões só do SG da EC2 |
| **Acesso administrativo** | Sem SSH e sem porta 22: deploy por **SSM Run Command** e diagnóstico por **Session Manager** (túnel de porta para o Swagger) |
| **Origem da API** | O header secreto `X-Origin-Verify` é injetado pelo CloudFront e conferido no Traefik. Quem chamar a origem direto recebe 404 |
| **Superfície da API** | Na demo, o gateway expõe o catálogo **só para leitura** (`GET`). A escrita volta quando houver autorização de administrador |
| **Segredos** | Ficam no SSM `SecureString`. A senha master do RDS é *write-only* (`password_wo`) e **nunca vai para o state**. O env file mora em `tmpfs` e é apagado ao fim do deploy |
| **Instância e containers** | IMDSv2 obrigatório, disco criptografado, `no-new-privileges` e limites de memória, CPU e PIDs por container |
| **Supply chain** | Imagens imutáveis com tag igual ao SHA e scan on push no ECR. Versões fixadas no compose |
| **Borda** | TLS 1.2+ e HSTS. Os buckets são privados e acessados só via **OAC** |
| **Menor privilégio** | Um usuário de CI por repositório, só com as ações que aquele pipeline usa |

---

<a id="decisoes"></a>

## 🧠 Decisões de arquitetura

Cada escolha foi registrada como ADR, com contexto, alternativas e trade-offs. As principais:

| ADR | Decisão | Por quê | Trade-off aceito |
|---|---|---|---|
| 001 | **CloudFront único** para SPA, API e imagens | Mesma origem: sem CORS, sem preflight, um TLS só | O fallback da SPA exige uma CloudFront Function (não dá para usar *custom error response*) |
| 003 | **Migrations como job** antes do `up` | Sem disputa de lock entre réplicas, e é a mesma imagem testada | As migrations precisam ser *backward-compatible* (expand/contract) |
| 004 | **Segredos fora do Terraform state** | O state não vira um cofre de senhas | O `origin-verify` fica no state, de forma consciente |
| 006 | **ARM64 (Graviton) com cross-compile** | ~20% mais barato, e o build é rápido sem emulação | Os Dockerfiles precisam de `--platform`/`TARGETARCH` |
| 008 | **Agenda de liga/desliga** | Paga-se só o horário útil (~56% de economia) | Fora do horário a API fica offline e a SPA avisa |
| 010 | **SQS com long polling de 20 s** | ~85% menos requests vazios | Nenhum: a latência de entrega não muda |
| 012 | **Cloudflare Tunnel** como origem da API | Sem IP fixo, sem porta aberta, HTTPS de ponta a ponta | Duas CDNs em cadeia (+10 a 30 ms) |
| 013 | **Disjuntor de custo** com Budget Actions | O mês nunca estoura o orçamento | Se estourar, a demo fica fora até o dia 1 |
| 015 | **CI com usuário IAM de máquina** | O OIDC é bloqueado pela SCP do plano gratuito da AWS | Chave de longa duração, com rotação mensal |

---

## 🛠️ Stack

| Camada | Tecnologias |
|---|---|
| **Backend** | .NET 8, ASP.NET Core, Carter (Minimal APIs), MediatR (CQRS), FluentValidation, Mapster, EF Core 8 + Npgsql, ASP.NET Identity + JWT |
| **Comunicação** | Ocelot (gateway), gRPC (`Grpc.AspNetCore`), MassTransit 8 sobre Amazon SNS/SQS |
| **Pagamento** | Efí (Pix) com mTLS e OAuth2, QRCoder |
| **Frontend** | Angular 19, Tailwind CSS 4, Flowbite, Angular Material ([repositório](https://github.com/mayconbaptista/bnEshop-ecommerce)) |
| **Dados** | PostgreSQL 16 (local) e Amazon RDS PostgreSQL (AWS), Amazon S3 |
| **Infra** | Terraform ≥ 1.11, AWS (CloudFront, EC2 Graviton, RDS, S3, ECR, SNS/SQS, SSM, EventBridge Scheduler, Budgets, CloudWatch, ACM), Cloudflare (DNS e Tunnel), Traefik v3 |
| **Dev local** | Docker Compose, LocalStack (S3, SQS, SNS), Visual Studio 2022 |
| **CI/CD** | GitHub Actions, Docker Buildx (ARM64), SSM Run Command |

---

<a id="rodar-local"></a>

## 💻 Rodando localmente

**Pré-requisitos:** [Docker Desktop](https://www.docker.com/), [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) e, opcionalmente, o [Visual Studio 2022](https://visualstudio.microsoft.com/pt-br/) e o [DBeaver](https://dbeaver.io/).

```powershell
git clone https://github.com/mayconbaptista/BomNegocio_v2.git
cd BomNegocio_v2
Copy-Item .env.example .env   # os exemplos já são coerentes entre si; só a Efí exige credenciais reais
```

**Opção A: Visual Studio.** Abra o `BomNegocio.sln` e rode o perfil **`geral`** do Docker Compose.

**Opção B: linha de comando**, ativando os profiles do compose:

```powershell
docker compose `
  --profile postgresql_db --profile localstack `
  --profile auth_api --profile catalog_api --profile cart_api --profile order_api `
  --profile getway_webapi up --build
```

<details>
<summary><b>Variáveis do <code>.env</code></b></summary>

<br>

| Variável | Para quê |
|---|---|
| `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` | Postgres local. O script de init cria os databases `auth`, `cart` e `orders`; o `catalog` é o `POSTGRES_DB` |
| `AUTH_DB_CONNECTION`, `CART_DB_CONNECTION`, `CATALOG_DB_CONNECTION`, `ORDER_DB_CONNECTION` | Uma connection string por serviço. Formato: `Host=bom_negocio_db;Port=5432;Database=<db>;Username=<user>;Password=<senha>` |
| `AWS_REGION`, `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY` | Credenciais **fake** do LocalStack (ex.: `us-east-1`, `test`, `test`) |
| `LOCALSTACK_AUTH_TOKEN` | Token da sua conta LocalStack, se a versão da imagem exigir |
| `DEV_CERT_PASSWORD` | Senha do certificado HTTPS de desenvolvimento (`dotnet dev-certs https`) |
| `EFI_CREDENTIALS_CLIENT_ID`, `EFI_CREDENTIALS_CLIENT_SECRET`, `EFI_CERTIFICATE_PASSWORD` | Credenciais de **homologação** da Efí. Sem o certificado, o Order não sobe (veja o [roadmap](#roadmap)) |

</details>

| Serviço | URL local |
|---|---|
| Gateway | http://localhost:8080 |
| Auth · Swagger | http://localhost:8235/swagger |
| Catalog · Swagger | http://localhost:8989/swagger (gRPC em `:5052`) |
| Cart · Swagger | http://localhost:8087/swagger |
| Order · Swagger | http://localhost:8888/swagger |
| LocalStack | http://localhost:4566 |
| PostgreSQL | `localhost:5432` |

**Testar a API:** importe a [coleção do Postman](https://drive.google.com/file/d/1H_d5KJSrrq_29GXND5aJUdOB7h1OElDJ/view?usp=drive_link) (*File → Import*).
**Frontend:** siga o [README do frontend](https://github.com/mayconbaptista/bnEshop-ecommerce). O `ng serve` aponta para o gateway em `localhost:8080`.

<details>
<summary><b>Criando uma migration (EF Core)</b></summary>

<br>

No *Package Manager Console* do Visual Studio:

```powershell
Add-Migration NomeDaMigration -Project Catalog.Api -StartupProject Catalog.Api -OutputDir Data/Migrations
```

Ou pela CLI:

```powershell
dotnet ef migrations add NomeDaMigration --project Catalog.Api --output-dir Data/Migrations
```

Em Development, as migrations são aplicadas no startup. Na AWS, rodam como job (`--migrate`) dentro do deploy.

</details>

---

## 📁 Estrutura do repositório

```text
BomNegocio_v2/
├── Getway.WebApi/            # API Gateway (Ocelot)
├── Auth.WebApi/              # Identidade e emissão de JWT
├── Catalog.Api/              # Catálogo: Carter + CQRS + servidor gRPC + S3
├── Cart.WebApi/              # Carrinho: Carter + CQRS + cliente gRPC
├── Order.Domain/             # DDD: entidades, value objects, eventos de domínio
├── Order.Application/        # Casos de uso (CQRS) e handlers de eventos
├── Order.Infrastructure/     # EF Core, interceptors, integração Pix (Efí)
├── Order.WebApi/             # API do Order
├── Order.Domain.Test/        # Testes de domínio (xUnit)
├── BuildBlocks.Domain/       # Abstrações de CQRS, exceções, value objects
├── BuildBlocks.WebApi/       # Behaviors, exception handler (ProblemDetails), filtros
├── BuildInBlocks.Messaging/  # Eventos de integração + MassTransit (SNS/SQS)
├── infra/                    # Terraform (14 módulos + ambiente staging) e scripts
├── deploy/staging/           # deploy.sh, power.sh, bootstrap-db.sh
├── docker-compose*.yml       # Local (LocalStack) e staging (EC2)
└── .github/workflows/        # CI por serviço, deploy e power staging
```

---

<a id="roadmap"></a>

## 🧭 Roadmap

Os débitos técnicos ficam registrados abertamente, porque saber o que falta faz parte da arquitetura.

- [ ] **Upload de imagens pelo front**, restrito a administradores (próxima versão)
- [ ] Autorização de administrador nas rotas de escrita do Catalog (na demo, o gateway já bloqueia tudo que não é `GET`) e Swagger só em `Development`
- [ ] **Transactional Outbox** (MassTransit EF Outbox) para não perder eventos entre o banco e o barramento
- [ ] Testes no CI: `Cart.Tests`, `Order.Domain.Test` e `ng test` headless, com gate de cobertura
- [ ] Degradação graciosa do Pix: o Order deve subir mesmo sem o certificado da Efí
- [ ] Modo demonstração fora do horário (catálogo com dados mock)
- [ ] JWT em cookie `HttpOnly` (a mesma origem já permite)
- [ ] OIDC no lugar das access keys do CI, quando a conta permitir

---

<div align="center">

**Feito por Maycon** · Desenvolvedor Full Stack .NET e Angular · Arquitetura de software

[![LinkedIn](https://img.shields.io/badge/LinkedIn-Vamos_conversar-0A66C2?style=for-the-badge&logo=linkedin&logoColor=white)](https://www.linkedin.com/in/maycon-douglas-santos-0a55b018b/)
[![GitHub](https://img.shields.io/badge/GitHub-mayconbaptista-181717?style=for-the-badge&logo=github&logoColor=white)](https://github.com/mayconbaptista)

Se este projeto foi útil ou interessante, deixe uma ⭐

</div>
