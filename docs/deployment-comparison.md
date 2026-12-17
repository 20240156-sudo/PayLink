# PayLink Deployment Platform Comparison

## 1. Objective

This document compares the local Docker Compose deployment with two cloud deployment options for PayLink: Render and Microsoft Azure Container Apps.

The comparison considers setup complexity, cost, scalability, infrastructure requirements, and suitability for the university project.

## 2. Option A: Local Deployment Using Docker Compose

**Status: Implemented and locally verified.**

The local environment uses Docker Compose to run:

- PayLink API.
- PostgreSQL database.
- Mock Billers service.
- RabbitMQ message broker.

**Advantages:**
- No cloud hosting cost during local development.
- Reproducible environment across team members.
- Easy integration between application services.
- Suitable for development, testing, and demonstrations.
- Health checks help verify service readiness.

**Disadvantages:**
- Requires Docker Desktop and sufficient local resources.
- Application availability depends on the host machine.
- Does not provide public hosting by itself.
- Production-level backups and monitoring require additional configuration.

## 3. Option B: Render

**Status: Selected as the preferred cloud option; deployment has not yet been verified.**

Proposed deployment:

- PayLink API: Render Web Service using Docker.
- PostgreSQL: Render Managed PostgreSQL.
- RabbitMQ: Separately hosted broker with persistent storage.
- Mock Billers: Used only where required for testing.

**Advantages:**
- Straightforward GitHub integration.
- Supports Docker-based applications.
- Managed PostgreSQL reduces database administration.
- Suitable for small applications and demonstrations.

**Disadvantages:**
- RabbitMQ requires separate hosting and configuration.
- Service plans may have resource and availability limitations.
- Multiple services increase total cost.
- Actual suitability depends on current pricing and service availability.

## 4. Option C: Microsoft Azure Container Apps

**Status: Evaluated as an alternative; deployment has not been verified.**

Proposed deployment:

- PayLink API: Azure Container App.
- PostgreSQL: Azure Database for PostgreSQL or another managed provider.
- RabbitMQ: Separately provisioned broker or hosted messaging service.
- Mock Billers: Separate container app when required.

**Advantages:**
- Supports containerized .NET applications.
- Provides autoscaling capabilities.
- Integrates with monitoring and secret-management services.
- Suitable for applications that may need more advanced cloud infrastructure.

**Disadvantages:**
- More complex initial configuration.
- PostgreSQL and RabbitMQ require additional resources.
- Costs depend on resource consumption and selected services.
- Requires more cloud infrastructure knowledge.

## 5. Comparison

| Criterion | Local Docker Compose | Render | Azure Container Apps |
|---|---|---|---|
| Implementation status | Implemented and verified locally | Not deployed | Not deployed |
| Setup complexity | Low | Low to Medium | Medium to High |
| Docker support | Yes | Yes | Yes |
| PostgreSQL | Local container | Managed option | Separate managed service |
| RabbitMQ | Local container | Separate service | Separate broker/service |
| Public availability | No, by default | Yes | Yes |
| Scalability | Limited by host machine | Plan-dependent | Advanced autoscaling |
| Cost | No cloud hosting cost | Depends on plans | Depends on resources |
| Best use | Development and testing | Simple cloud hosting | More advanced cloud deployment |

## 6. Recommendation

Docker Compose is the verified deployment approach for the current development and integration environment.

Render is selected as the preferred cloud deployment option for a future demonstration because of its relatively simple setup and GitHub integration.

Azure Container Apps remains a suitable alternative if the project requires more advanced scaling and cloud infrastructure capabilities.

The cloud options are architectural evaluations, not completed deployments. They must not be considered production-tested.

## 7. Cost Considerations

No fixed monthly cost is stated because neither cloud option has been deployed and the final service configuration has not been selected.

Before deployment, the team should verify current pricing for:

- API hosting.
- Managed PostgreSQL.
- RabbitMQ hosting and persistent storage.
- Network usage and additional resources.

## 8. References

- Render Pricing: https://render.com/pricing
- Render Documentation: https://render.com/docs
- Azure Container Apps Pricing: https://azure.microsoft.com/pricing/details/container-apps/
- Azure Container Apps Documentation: https://learn.microsoft.com/azure/container-apps
- Docker Compose Documentation: https://docs.docker.com/compose/