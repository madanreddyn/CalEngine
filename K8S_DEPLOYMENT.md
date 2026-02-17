# CalEngine AKS Deployment Guide

This guide provides comprehensive instructions for building, deploying, and managing CalEngine in Azure Kubernetes Service (AKS).

## Prerequisites

### Required Tools
- **Docker**: For building container images
  - Windows: [Docker Desktop](https://www.docker.com/products/docker-desktop)
  - Linux: `sudo apt-get install docker.io`
  - macOS: `brew install docker`

- **Azure CLI**: For AKS cluster access
  ```bash
  # Install from https://docs.microsoft.com/en-us/cli/azure/install-azure-cli
  az --version  # Verify installation
  ```

- **kubectl**: For Kubernetes management
  ```bash
  # Install from https://kubernetes.io/docs/tasks/tools/
  kubectl version --client
  ```

- **Git**: For version control (optional)

### Azure Resources
- Active Azure subscription
- Azure Container Registry (ACR) for storing Docker images
- Azure Kubernetes Service (AKS) cluster running Kubernetes 1.24+

## Quick Start

### 1. Build and Deploy (Automated)

#### Using PowerShell (Windows)
```powershell
cd scripts
./Deploy-AKS.ps1 -RegistryName "calengineacr" -ResourceGroup "calengine-rg" -AksCluster "calengine-aks"
```

#### Using Bash (Linux/macOS)
```bash
cd scripts
chmod +x deploy-aks.sh
./deploy-aks.sh
```

### 2. Manual Step-by-Step Deployment

#### Step 1: Build Docker Image
```bash
docker build -t calengine-api:latest -f Dockerfile .
```

#### Step 2: Login to Azure
```bash
az login
az acr login --name <your-registry-name>
```

#### Step 3: Tag and Push Image
```bash
docker tag calengine-api:latest <registry>.azurecr.io/calengine-api:latest
docker push <registry>.azurecr.io/calengine-api:latest
```

#### Step 4: Configure kubectl
```bash
az aks get-credentials --resource-group <resource-group> --name <cluster-name>
```

#### Step 5: Deploy to AKS
```bash
# Create namespace
kubectl create namespace calengine

# Apply configurations
kubectl apply -f k8s/config.yaml -n calengine
kubectl apply -f k8s/deployment.yaml -n calengine
kubectl apply -f k8s/service.yaml -n calengine
kubectl apply -f k8s/ingress.yaml -n calengine
```

## Kubernetes Architecture

### Deployment Structure
```
calengine (Namespace)
├── Deployment
│   ├── 3x CalEngine API Pods (replicas=3)
│   └── 1x Redis Pod (optional, for caching)
├── Service (ClusterIP)
│   └── Port 80 → Container 8000
├── Ingress (NGINX)
│   └── TLS termination
├── HorizontalPodAutoscaler
│   ├── Min replicas: 3
│   └── Max replicas: 10
├── PodDisruptionBudget
│   └── Min available: 2
└── NetworkPolicy
    ├── Ingress from NGINX
    └── Egress for DNS and HTTP
```

### Resource Limits
- **CPU Request**: 250m, **Limit**: 500m
- **Memory Request**: 256Mi, **Limit**: 512Mi
- **Pods**: Min 3, Max 10 (autoscaled by HPA)

## Management

### View Deployment Status
```bash
# Get pods
kubectl get pods -n calengine

# Get services
kubectl get svc -n calengine

# Get ingress
kubectl get ingress -n calengine

# Describe deployment
kubectl describe deployment calengine-api -n calengine
```

### View Logs
```bash
# Get logs from a pod
kubectl logs <pod-name> -n calengine

# Follow logs in real-time
kubectl logs -f <pod-name> -n calengine

# Get logs from all pods
kubectl logs -l app=calengine -n calengine --all-containers=true
```

### Check Health
```bash
# Check pod health
kubectl get pods -n calengine -o wide

# Port forward to test
kubectl port-forward svc/calengine-api 8080:80 -n calengine
# Then access http://localhost:8080/api/v2/health
```

### Update Deployment
```bash
# Update image
kubectl set image deployment/calengine-api calengine-api=<new-image> -n calengine

# Rollout status
kubectl rollout status deployment/calengine-api -n calengine

# Rollback if needed
kubectl rollout undo deployment/calengine-api -n calengine
```

### Scale Manually
```bash
# Scale to specific number
kubectl scale deployment calengine-api --replicas=5 -n calengine

# Check HPA status
kubectl get hpa -n calengine
kubectl describe hpa calengine-api -n calengine
```

## Configuration

### Environment Variables
Edit `k8s/deployment.yaml` to modify:
- `ASPNETCORE_ENVIRONMENT`: Production/Development
- `CalEngine__CacheEnabled`: Enable/disable Redis caching
- `CalEngine__LogLevel`: Information/Debug/Warning
- `CalEngine__MaxWorkers`: Number of parallel workers

### ConfigMap
Modify `k8s/config.yaml` to change:
- `appsettings.json`: Application settings
- Logging configuration
- Cache TTL settings

### Redis (Optional)
To enable caching:
1. Update `CalEngine__CacheEnabled=true` in deployment
2. Update `CalEngine__RedisUrl=redis://redis:6379` 

Redis is defined in `k8s/config.yaml` and auto-deployed.

## Monitoring & Observability

### Health Checks
- **Liveness Probe**: `/api/v2/health/live` (TCP on 8000)
- **Readiness Probe**: `/api/v2/health/ready` (TCP on 8000)
- **Startup Delay**: 15 seconds
- **Check Interval**: 30 seconds

### Metrics
- CPU and Memory utilization exposed on port 8000
- Prometheus format: `/metrics`

### Logging
- **Format**: Structured JSON
- **Location**: `/app/logs/calengine.json` (inside container)
- **Retention**: 30 days (configurable)

## High Availability

### Pod Distribution
- **Anti-affinity**: Spreads pods across nodes
- **Topology spread**: Ensures even distribution
- **Min replicas**: 3 (for AZ redundancy)
- **PDB**: Minimum 2 pods always available during disruptions

### Scaling
- **HPA Metrics**: CPU (70%), Memory (80%)
- **Scale Up**: Immediate (0 second stabilization)
- **Scale Down**: 5 minute stabilization window

### Network
- **Service Type**: ClusterIP (internal only)
- **Ingress**: NGINX with TLS termination
- **Network Policy**: Enforces communication rules

## Security

### Pod Security
- **Non-root user**: UID 1000
- **Read-only filesystem**: Except for logs and data
- **No privilege escalation**: Disabled
- **Dropped capabilities**: ALL

### RBAC
- **Service Account**: calengine-api
- **Role**: ConfigMap read permissions only
- **No admin privileges**: Least privilege principle

### Network Security
- **Ingress only from**: NGINX Ingress
- **Egress**: DNS (53) and internal traffic only
- **Network Policy**: Enforced per pod

## Troubleshooting

### Pod Not Starting
```bash
# Check pod events
kubectl describe pod <pod-name> -n calengine

# Check logs
kubectl logs <pod-name> -n calengine

# Check node resources
kubectl describe nodes
```

### High Memory Usage
```bash
# Check current usage
kubectl top pod -n calengine
kubectl top node

# Adjust limits in deployment.yaml
# Restart pods to apply changes
kubectl rollout restart deployment/calengine-api -n calengine
```

### Ingress Not Working
```bash
# Check ingress
kubectl get ingress -n calengine
kubectl describe ingress calengine-api -n calengine

# Check NGINX controller
kubectl get pods -n ingress-nginx
kubectl logs -n ingress-nginx <controller-pod>
```

### DNS Resolution Issues
```bash
# Test DNS from pod
kubectl run -it --rm debug --image=alpine --restart=Never -n calengine -- sh
nslookup redis.calengine.svc.cluster.local
```

## Production Checklist

- [ ] Update container image tag (avoid `latest`)
- [ ] Configure TLS certificates (cert-manager)
- [ ] Set `ASPNETCORE_ENVIRONMENT=Production`
- [ ] Enable Redis caching if needed
- [ ] Configure resource requests/limits appropriately
- [ ] Set up monitoring and alerting
- [ ] Configure log aggregation (Azure Monitor/ELK)
- [ ] Test health check endpoints
- [ ] Verify network policies
- [ ] Review RBAC permissions
- [ ] Test scaling (HPA)
- [ ] Implement backup strategy
- [ ] Document runbooks for common issues

## Cleanup

To remove CalEngine from AKS:
```bash
# Delete namespace (removes all resources)
kubectl delete namespace calengine

# Or delete individual resources
kubectl delete -f k8s/ -n calengine
```

## Support

For issues, refer to:
- [Kubernetes Documentation](https://kubernetes.io/docs/)
- [AKS Documentation](https://docs.microsoft.com/en-us/azure/aks/)
- [NGINX Ingress](https://kubernetes.github.io/ingress-nginx/)
- CalEngine API Documentation: `/api/v2/swagger`
