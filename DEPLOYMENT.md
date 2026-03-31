# 🚀 Deployment Guide — AWS ECS Fargate & Azure Container Apps

> **Goal:** Deploy this microservice system to a **serverless container** platform
> where you don't manage any VMs or Kubernetes nodes.
>
> - **AWS:** ECS Fargate
> - **Azure:** Azure Container Apps (ACA)
>
> Both are "bring your container image, we handle the compute" services.

---

## Table of Contents

1. [Prerequisites](#1-prerequisites)
2. [Dockerize Each Service](#2-dockerize-each-service)
3. [Docker Compose (Local Testing)](#3-docker-compose-local-testing)
4. [AWS ECS Fargate Deployment](#4-aws-ecs-fargate-deployment)
5. [Azure Container Apps Deployment](#5-azure-container-apps-deployment)
6. [Managed Services for Dependencies](#6-managed-services-for-dependencies)
7. [CI/CD Pipeline](#7-cicd-pipeline)
8. [Environment Variables Reference](#8-environment-variables-reference)
9. [Monitoring & Logging in the Cloud](#9-monitoring--logging-in-the-cloud)

---

## 1. Prerequisites

| Tool          | Purpose                        | Install                          |
|---------------|--------------------------------|----------------------------------|
| Docker        | Build container images         | https://docs.docker.com/install/ |
| AWS CLI v2    | Interact with AWS              | `winget install Amazon.AWSCLI`   |
| Azure CLI     | Interact with Azure            | `winget install Microsoft.AzureCLI` |
| .NET 8 SDK    | Build the .NET projects        | Already installed                |

---

## 2. Dockerize Each Service

Create a `Dockerfile` in each service folder. Here's a template that works for all services:

### `Ecommerce.Services.Order/Dockerfile`

```dockerfile
# ── Stage 1: Build ──
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy solution and project files first (layer caching for NuGet restore)
COPY Ecommerce.Microservices.slnx .
COPY Ecommerce.Shared/Ecommerce.Shared.csproj Ecommerce.Shared/
COPY Ecommerce.Services.Order/Ecommerce.Services.Order.csproj Ecommerce.Services.Order/

# Restore NuGet packages (cached unless .csproj files change)
RUN dotnet restore Ecommerce.Services.Order/Ecommerce.Services.Order.csproj

# Copy all source code and build
COPY . .
RUN dotnet publish Ecommerce.Services.Order/Ecommerce.Services.Order.csproj \
    -c Release -o /app/publish --no-restore

# ── Stage 2: Runtime ──
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

# Non-root user for security
RUN adduser --disabled-password --gecos "" appuser
USER appuser

COPY --from=build /app/publish .

# Health check (ECS and ACA use this to know if the container is healthy)
HEALTHCHECK --interval=30s --timeout=5s --retries=3 \
    CMD curl -f http://localhost:8080/health || exit 1

EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "Ecommerce.Services.Order.dll"]
```

> **Repeat for each service** — just change the project name:
> `Ecommerce.Services.Product`, `Ecommerce.Services.Inventory`,
> `Ecommerce.Services.Payment`, `Ecommerce.ApiGateway`.

---

## 3. Docker Compose (Local Testing)

Create `docker-compose.yml` at the solution root to run everything locally:

```yaml
version: '3.8'

services:
  # ── Infrastructure ──
  rabbitmq:
    image: rabbitmq:3-management
    ports:
      - "5672:5672"    # AMQP
      - "15672:15672"  # Management UI
    environment:
      RABBITMQ_DEFAULT_USER: guest
      RABBITMQ_DEFAULT_PASSWORD: guest

  redis:
    image: redis:7-alpine
    ports:
      - "6379:6379"

  sqlserver:
    image: mcr.microsoft.com/mssql/server:2022-latest
    environment:
      SA_PASSWORD: "YourStrong!Passw0rd"
      ACCEPT_EULA: "Y"
    ports:
      - "1433:1433"

  # ── Microservices ──
  product-service:
    build:
      context: .
      dockerfile: Ecommerce.Services.Product/Dockerfile
    ports:
      - "5001:8080"
    environment:
      - ConnectionStrings__DefaultConnection=Server=sqlserver;Database=ProductDb;User=sa;Password=YourStrong!Passw0rd;TrustServerCertificate=True
      - RabbitMq__Host=rabbitmq
      - Redis__ConnectionString=redis:6379
      - Jwt__SecretKey=YourSuperSecretKeyForJwtTokenGeneration2024!
    depends_on:
      - sqlserver
      - rabbitmq
      - redis

  inventory-service:
    build:
      context: .
      dockerfile: Ecommerce.Services.Inventory/Dockerfile
    ports:
      - "5002:8080"
    environment:
      - ConnectionStrings__DefaultConnection=Server=sqlserver;Database=InventoryDb;User=sa;Password=YourStrong!Passw0rd;TrustServerCertificate=True
      - RabbitMq__Host=rabbitmq
      - Redis__ConnectionString=redis:6379
      - Jwt__SecretKey=YourSuperSecretKeyForJwtTokenGeneration2024!
    depends_on:
      - sqlserver
      - rabbitmq
      - redis

  order-service:
    build:
      context: .
      dockerfile: Ecommerce.Services.Order/Dockerfile
    ports:
      - "5003:8080"
    environment:
      - ConnectionStrings__DefaultConnection=Server=sqlserver;Database=OrderDb;User=sa;Password=YourStrong!Passw0rd;TrustServerCertificate=True
      - RabbitMq__Host=rabbitmq
      - Redis__ConnectionString=redis:6379
      - Jwt__SecretKey=YourSuperSecretKeyForJwtTokenGeneration2024!
    depends_on:
      - sqlserver
      - rabbitmq
      - redis

  payment-service:
    build:
      context: .
      dockerfile: Ecommerce.Services.Payment/Dockerfile
    ports:
      - "5004:8080"
    environment:
      - ConnectionStrings__DefaultConnection=Server=sqlserver;Database=PaymentDb;User=sa;Password=YourStrong!Passw0rd;TrustServerCertificate=True
      - RabbitMq__Host=rabbitmq
      - Jwt__SecretKey=YourSuperSecretKeyForJwtTokenGeneration2024!
    depends_on:
      - sqlserver
      - rabbitmq

  api-gateway:
    build:
      context: .
      dockerfile: Ecommerce.ApiGateway/Dockerfile
    ports:
      - "5000:8080"
    environment:
      - Jwt__SecretKey=YourSuperSecretKeyForJwtTokenGeneration2024!
    depends_on:
      - product-service
      - inventory-service
      - order-service
      - payment-service
```

**Run locally:**
```bash
docker-compose up --build
```

---

## 4. AWS ECS Fargate Deployment

### 4.1 Push Images to ECR (Elastic Container Registry)

```bash
# Create repositories (one per service)
aws ecr create-repository --repository-name ecommerce/product-service
aws ecr create-repository --repository-name ecommerce/inventory-service
aws ecr create-repository --repository-name ecommerce/order-service
aws ecr create-repository --repository-name ecommerce/payment-service
aws ecr create-repository --repository-name ecommerce/api-gateway

# Login to ECR
aws ecr get-login-password --region ap-south-1 | \
  docker login --username AWS --password-stdin <ACCOUNT_ID>.dkr.ecr.ap-south-1.amazonaws.com

# Build and push (example for order-service)
docker build -t ecommerce/order-service -f Ecommerce.Services.Order/Dockerfile .
docker tag ecommerce/order-service:latest <ACCOUNT_ID>.dkr.ecr.ap-south-1.amazonaws.com/ecommerce/order-service:latest
docker push <ACCOUNT_ID>.dkr.ecr.ap-south-1.amazonaws.com/ecommerce/order-service:latest
```

### 4.2 Create ECS Cluster

```bash
aws ecs create-cluster --cluster-name ecommerce-cluster --capacity-providers FARGATE
```

### 4.3 Task Definition (one per service)

Create `task-definition-order.json`:

```json
{
  "family": "order-service",
  "networkMode": "awsvpc",
  "requiresCompatibilities": ["FARGATE"],
  "cpu": "512",
  "memory": "1024",
  "executionRoleArn": "arn:aws:iam::<ACCOUNT_ID>:role/ecsTaskExecutionRole",
  "containerDefinitions": [
    {
      "name": "order-service",
      "image": "<ACCOUNT_ID>.dkr.ecr.ap-south-1.amazonaws.com/ecommerce/order-service:latest",
      "portMappings": [
        { "containerPort": 8080, "protocol": "tcp" }
      ],
      "environment": [
        { "name": "ASPNETCORE_ENVIRONMENT", "value": "Production" },
        { "name": "RabbitMq__Host", "value": "<AmazonMQ-endpoint>" },
        { "name": "Redis__ConnectionString", "value": "<ElastiCache-endpoint>:6379" }
      ],
      "secrets": [
        {
          "name": "ConnectionStrings__DefaultConnection",
          "valueFrom": "arn:aws:secretsmanager:ap-south-1:<ACCOUNT_ID>:secret:ecommerce/order-db-conn"
        },
        {
          "name": "Jwt__SecretKey",
          "valueFrom": "arn:aws:secretsmanager:ap-south-1:<ACCOUNT_ID>:secret:ecommerce/jwt-secret"
        }
      ],
      "logConfiguration": {
        "logDriver": "awslogs",
        "options": {
          "awslogs-group": "/ecs/order-service",
          "awslogs-region": "ap-south-1",
          "awslogs-stream-prefix": "ecs"
        }
      },
      "healthCheck": {
        "command": ["CMD-SHELL", "curl -f http://localhost:8080/health || exit 1"],
        "interval": 30,
        "timeout": 5,
        "retries": 3
      }
    }
  ]
}
```

```bash
aws ecs register-task-definition --cli-input-json file://task-definition-order.json
```

### 4.4 Create ECS Service with ALB

```bash
# Create the service (runs 2 tasks = 2 containers for high availability)
aws ecs create-service \
  --cluster ecommerce-cluster \
  --service-name order-service \
  --task-definition order-service:1 \
  --desired-count 2 \
  --launch-type FARGATE \
  --network-configuration "awsvpcConfiguration={subnets=[subnet-xxx,subnet-yyy],securityGroups=[sg-xxx],assignPublicIp=ENABLED}" \
  --load-balancers "targetGroupArn=arn:aws:elasticloadbalancing:...,containerName=order-service,containerPort=8080"
```

### 4.5 ECS Fargate Architecture

```
Internet → ALB (Application Load Balancer)
              │
              ├── /api/products  → Target Group → Fargate Task (Product Svc × 2)
              ├── /api/inventory → Target Group → Fargate Task (Inventory Svc × 2)
              ├── /api/orders    → Target Group → Fargate Task (Order Svc × 2)
              └── /api/payments  → Target Group → Fargate Task (Payment Svc × 2)
                                                         │
                                                         ▼
                                    ┌─────────────────────────────────┐
                                    │  AmazonMQ (managed RabbitMQ)    │
                                    │  ElastiCache (managed Redis)    │
                                    │  RDS SQL Server (managed DB)    │
                                    └─────────────────────────────────┘
```

> **Cost tip:** For a demo, use `cpu=256, memory=512` and `desired-count=1` to
> stay within the free tier.

---

## 5. Azure Container Apps Deployment

Azure Container Apps (ACA) is the Azure equivalent of ECS Fargate — serverless
containers with built-in scaling, no Kubernetes management needed.

### 5.1 Push Images to Azure Container Registry (ACR)

```bash
# Create ACR
az acr create --name ecommerceacr --resource-group ecommerce-rg --sku Basic

# Login
az acr login --name ecommerceacr

# Build and push
docker build -t ecommerceacr.azurecr.io/order-service:latest -f Ecommerce.Services.Order/Dockerfile .
docker push ecommerceacr.azurecr.io/order-service:latest
```

### 5.2 Create Container Apps Environment

```bash
# Create the environment (shared network for all services)
az containerapp env create \
  --name ecommerce-env \
  --resource-group ecommerce-rg \
  --location centralindia
```

### 5.3 Deploy Each Service as a Container App

```bash
az containerapp create \
  --name order-service \
  --resource-group ecommerce-rg \
  --environment ecommerce-env \
  --image ecommerceacr.azurecr.io/order-service:latest \
  --registry-server ecommerceacr.azurecr.io \
  --target-port 8080 \
  --ingress external \
  --cpu 0.5 --memory 1.0Gi \
  --min-replicas 1 \
  --max-replicas 5 \
  --secrets "db-conn=<connection-string>" "jwt-secret=<jwt-key>" \
  --env-vars \
    "ConnectionStrings__DefaultConnection=secretref:db-conn" \
    "RabbitMq__Host=<azure-service-bus-or-rabbitmq-endpoint>" \
    "Redis__ConnectionString=<azure-redis-endpoint>:6380,ssl=True" \
    "Jwt__SecretKey=secretref:jwt-secret"
```

### 5.4 Azure Container Apps Architecture

```
Internet → Azure Front Door / Custom Domain
              │
              ▼
       Container Apps Environment (shared virtual network)
              │
              ├── order-service      (Container App, 1-5 replicas)
              ├── product-service    (Container App, 1-5 replicas)
              ├── inventory-service  (Container App, 1-5 replicas)
              └── payment-service    (Container App, 1-5 replicas)
                        │
                        ▼
         ┌────────────────────────────────────────┐
         │  Azure Service Bus (managed messaging)  │
         │  Azure Cache for Redis                  │
         │  Azure SQL Database                     │
         │  Application Insights (monitoring)      │
         └────────────────────────────────────────┘
```

> **Auto-scaling:** ACA scales from 0 to N replicas based on HTTP traffic or
> custom metrics (e.g., RabbitMQ queue depth). Scale to 0 when idle = no cost.

---

## 6. Managed Services for Dependencies

Instead of running RabbitMQ/Redis/SQL Server in containers, use managed services:

| Component  | AWS Managed Service          | Azure Managed Service          |
|------------|------------------------------|--------------------------------|
| RabbitMQ   | Amazon MQ for RabbitMQ       | Azure Service Bus (or CloudAMQP) |
| Redis      | Amazon ElastiCache (Redis)   | Azure Cache for Redis          |
| SQL Server | Amazon RDS for SQL Server    | Azure SQL Database             |
| Logging    | CloudWatch Logs + Insights   | Application Insights + Log Analytics |
| Secrets    | AWS Secrets Manager          | Azure Key Vault                |

**Why managed?** No patching, automatic backups, built-in HA, pay-per-use.

---

## 7. CI/CD Pipeline

### GitHub Actions Example (AWS ECS)

Create `.github/workflows/deploy.yml`:

```yaml
name: Build & Deploy to ECS Fargate

on:
  push:
    branches: [main]

env:
  AWS_REGION: ap-south-1
  ECR_REGISTRY: ${{ secrets.AWS_ACCOUNT_ID }}.dkr.ecr.ap-south-1.amazonaws.com

jobs:
  build-and-deploy:
    runs-on: ubuntu-latest
    strategy:
      matrix:
        service: [product-service, inventory-service, order-service, payment-service, api-gateway]
        include:
          - service: product-service
            dockerfile: Ecommerce.Services.Product/Dockerfile
          - service: inventory-service
            dockerfile: Ecommerce.Services.Inventory/Dockerfile
          - service: order-service
            dockerfile: Ecommerce.Services.Order/Dockerfile
          - service: payment-service
            dockerfile: Ecommerce.Services.Payment/Dockerfile
          - service: api-gateway
            dockerfile: Ecommerce.ApiGateway/Dockerfile

    steps:
      - uses: actions/checkout@v4

      - name: Configure AWS credentials
        uses: aws-actions/configure-aws-credentials@v4
        with:
          aws-access-key-id: ${{ secrets.AWS_ACCESS_KEY_ID }}
          aws-secret-access-key: ${{ secrets.AWS_SECRET_ACCESS_KEY }}
          aws-region: ${{ env.AWS_REGION }}

      - name: Login to ECR
        uses: aws-actions/amazon-ecr-login@v2

      - name: Build & Push
        run: |
          docker build -t $ECR_REGISTRY/ecommerce/${{ matrix.service }}:${{ github.sha }} \
            -f ${{ matrix.dockerfile }} .
          docker push $ECR_REGISTRY/ecommerce/${{ matrix.service }}:${{ github.sha }}

      - name: Deploy to ECS
        run: |
          aws ecs update-service \
            --cluster ecommerce-cluster \
            --service ${{ matrix.service }} \
            --force-new-deployment
```

---

## 8. Environment Variables Reference

| Variable                                | Description                    | Example                         |
|-----------------------------------------|--------------------------------|---------------------------------|
| `ConnectionStrings__DefaultConnection`  | SQL Server connection string   | `Server=...;Database=OrderDb`   |
| `RabbitMq__Host`                        | RabbitMQ hostname              | `rabbitmq` or managed endpoint  |
| `RabbitMq__Port`                        | RabbitMQ port                  | `5672`                          |
| `RabbitMq__Username`                    | RabbitMQ user                  | `guest`                         |
| `RabbitMq__Password`                    | RabbitMQ password              | `guest`                         |
| `Redis__ConnectionString`               | Redis connection string        | `redis:6379`                    |
| `Jwt__SecretKey`                        | JWT signing key (min 32 chars) | `YourSuperSecret...`            |
| `Jwt__Issuer`                           | JWT issuer claim               | `Ecommerce.Microservices`       |
| `Jwt__Audience`                         | JWT audience claim             | `Ecommerce.Users`               |
| `ASPNETCORE_ENVIRONMENT`               | Runtime environment            | `Development` or `Production`   |

---

## 9. Monitoring & Logging in the Cloud

### AWS CloudWatch

ECS Fargate automatically sends container stdout/stderr to CloudWatch Logs when
you configure `awslogs` log driver in the task definition.

**Query structured logs:**
```
fields @timestamp, @message
| filter @message like /Circuit OPENED/
| sort @timestamp desc
| limit 20
```

### Azure Application Insights

Add the NuGet package to each service:
```bash
dotnet add package Microsoft.ApplicationInsights.AspNetCore --version 2.22.0
```

In `Program.cs`:
```csharp
builder.Services.AddApplicationInsightsTelemetry();
```

**Query structured logs (KQL):**
```kusto
traces
| where message contains "Circuit OPENED"
| project timestamp, message, severityLevel
| order by timestamp desc
```

### Key Dashboards to Create

1. **Request rate & latency** per service (P50, P95, P99)
2. **Circuit breaker state** timeline (Open/Closed/HalfOpen)
3. **RabbitMQ queue depth** (messages waiting to be consumed)
4. **DLQ message count** (should be 0 normally — alert if > 0)
5. **Database connection pool** utilization
6. **Container CPU/Memory** usage (for scaling decisions)

---

*Document version: 1.0 — Ecommerce Microservices Demo Project*
