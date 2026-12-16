# PayLink Deployment Platform Comparison

## 1. Objective

This document compares two cloud deployment platforms for the PayLink application. The goal is to select a practical deployment option for the university project while considering cost, ease of deployment, scalability, and infrastructure requirements.

## 2. Platforms Compared

### Option A: Render (Selected)

Render is selected as the primary deployment platform because it provides a relatively simple deployment workflow and integrates with GitHub repositories.

**Proposed deployment:**
- PayLink API: Render Web Service using Docker.
- PostgreSQL: Render Managed PostgreSQL.
- RabbitMQ: Separately hosted private service with persistent storage.
- Mock Billers: Docker service for integration testing, if required.

**Advantages:**
- Simple GitHub integration and deployment workflow.
- Supports Docker-based applications.
- Managed PostgreSQL reduces database administration effort.
- Suitable for small projects and demonstrations.

**Disadvantages and risks:**
- Persistent RabbitMQ hosting requires additional configuration and cost.
- Free or low-cost plans may have resource and availability limitations.
- Multiple services can increase the total monthly cost.
- Production reliability depends on the selected service plans and configurations.

### Option B: Microsoft Azure Container Apps

Azure Container Apps is considered as an alternative deployment platform.

**Proposed deployment:**
- PayLink API: Azure Container App.
- PostgreSQL: Azure Database for PostgreSQL or another managed PostgreSQL provider.
- RabbitMQ: Separately provisioned broker or hosted messaging service.
- Mock Billers: Separate container app when needed.

**Advantages:**
- Advanced autoscaling capabilities.
- Suitable for containerized .NET applications.
- Supports managed identities, secrets, and monitoring integrations.
- Offers flexibility for future growth.

**Disadvantages and risks:**
- More complex initial configuration.
- Requires additional cloud resources for PostgreSQL and RabbitMQ.
- Costs can be higher depending on resource consumption.
- Requires more cloud infrastructure knowledge.

## 3. Comparison

| Criterion | Render | Azure Container Apps |
|---|---|---|
| Setup complexity | Low | Medium to High |
| Docker support | Yes | Yes |
| GitHub integration | Yes | Yes |
| PostgreSQL | Managed option | Separate managed service |
| RabbitMQ | Separate service | Separate broker/service |
| Autoscaling | Plan-dependent | Advanced autoscaling |
| Cost for a small assignment | Generally simpler to estimate | Depends on multiple resources |
| Operational complexity | Lower | Higher |

## 4. Final Decision

Render is selected as the primary deployment platform for PayLink.

The main reasons are:
- The project is a university assignment rather than a production-scale commercial system.
- The team needs a straightforward deployment process.
- Docker and GitHub integration support the existing development workflow.
- The platform reduces the infrastructure configuration effort.

Azure Container Apps remains a suitable alternative if the project requires more advanced scaling, monitoring, and cloud infrastructure capabilities.

## 5. Cost Considerations

The actual deployment cost depends on the selected service plans, resource usage, database size, and messaging infrastructure.

Before deployment, the team should verify the current pricing of:
- API hosting.
- Managed PostgreSQL.
- RabbitMQ hosting and persistent storage.
- Network usage and additional resources.

No fixed monthly cost is assumed in this comparison because the final service configuration has not yet been deployed.

## 6. References

- Render: https://render.com/pricing
- Render Documentation: https://render.com/docs
- Azure Container Apps Pricing: https://azure.microsoft.com/pricing/details/container-apps/
- Azure Container Apps Documentation: https://learn.microsoft.com/azure/container-apps/