# Deployment comparison

Local Docker Compose (used by the project) against two cloud options that were evaluated but not deployed.
Prices are USD list prices checked on 18 December 2026, without tax or bandwidth. Verify them on the providers' pricing pages.

| | Local: Docker Compose | PaaS: Render | Managed containers: Azure Container Apps |
|---|---|---|---|
| Set-up | One machine, self-hosted runner | API and RabbitMQ as services, managed PostgreSQL | API and RabbitMQ as container apps, PostgreSQL Flexible Server |
| Monthly cost | 0 cloud cost (own hardware and power) | about 20: API 7, RabbitMQ 7, PostgreSQL 6, plus storage | about 38: PostgreSQL B1ms with 32 GB 16, two mostly idle apps about 22 |
| Scaling | Limited to the laptop | Larger instance or more instances, chosen by plan | Automatic replica scaling |
| Risk | Single point of failure; laptop or runner offline stops deployment | Small instances may be too small for RabbitMQ; its data needs a persistent disk | Most configuration; cost grows with traffic; broker must stay at one always-on replica with persistent storage |

## Assumptions
- Render: Starter instances (0.5 CPU, 512 MB) and Basic-256mb PostgreSQL. Mock billers would add about 7.
- Azure: East US; two apps of 0.5 vCPU and 1 GiB, always on, billed at the idle rate, minus the free grant. Active traffic costs more.

## Decision
Local Docker Compose for this project: it meets the local deployment requirement at no cloud cost.
For a first public version, Render is the simpler and cheaper option. Azure Container Apps fits if automatic scaling is needed.
