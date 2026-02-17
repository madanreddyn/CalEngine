# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0-alpine AS build
WORKDIR /src

# Install curl for health checks during build
RUN apk add --no-cache curl

# Copy solution and project files for restore
COPY Memcal.sln .
COPY Directory.Build.props .
COPY nuget.config .
COPY src/CalEngine.Domain/CalEngine.Domain.csproj src/CalEngine.Domain/
COPY src/CalEngine.Application/CalEngine.Application.csproj src/CalEngine.Application/
COPY src/CalEngine.Infrastructure/CalEngine.Infrastructure.csproj src/CalEngine.Infrastructure/
COPY src/CalEngine.Api/CalEngine.Api.csproj src/CalEngine.Api/

# Restore dependencies
RUN dotnet restore --no-cache

# Copy source and build
COPY . .
RUN dotnet publish src/CalEngine.Api/CalEngine.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    --self-contained=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0-alpine AS runtime

# Install curl for health checks
RUN apk add --no-cache curl

WORKDIR /app

# Create non-root user with no home directory
RUN addgroup -g 1000 appgroup && \
    adduser -u 1000 -G appgroup -s /sbin/nologin -D appuser

# Copy published output
COPY --from=build --chown=appuser:appgroup /app/publish .

# Create required directories with proper permissions
RUN mkdir -p /app/logs /app/data/models && \
    chmod 755 /app && \
    chown -R appuser:appgroup /app

# Switch to non-root user
USER appuser

# Set working directory
WORKDIR /app

# Expose port
EXPOSE 8000

# Set environment variables
ENV ASPNETCORE_URLS=http://+:8000
ENV ASPNETCORE_ENVIRONMENT=Production
ENV DOTNET_RUNNING_IN_CONTAINER=true

# Health check for Kubernetes
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
    CMD curl -f http://localhost:8000/api/v2/health || exit 1

# Entry point
ENTRYPOINT ["dotnet", "CalEngine.Api.dll"]
