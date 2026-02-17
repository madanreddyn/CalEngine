#!/bin/bash

# CalEngine AKS Deployment Script
# Prerequisites:
# - Docker CLI installed and configured
# - Azure CLI (az) installed and logged in
# - kubectl installed and configured
# - An AKS cluster running

set -e

# Configuration
REGISTRY_NAME="${REGISTRY_NAME:-calengineacr}"
RESOURCE_GROUP="${RESOURCE_GROUP:-calengine-rg}"
AKS_CLUSTER="${AKS_CLUSTER:-calengine-aks}"
IMAGE_NAME="calengine-api"
IMAGE_TAG="${IMAGE_TAG:-latest}"
NAMESPACE="calengine"

# Colors for output
RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
NC='\033[0m' # No Color

echo -e "${YELLOW}CalEngine AKS Deployment${NC}"
echo "Registry: $REGISTRY_NAME"
echo "Cluster: $AKS_CLUSTER"
echo "Resource Group: $RESOURCE_GROUP"
echo ""

# Step 1: Build Docker image
echo -e "${YELLOW}[1/6] Building Docker image...${NC}"
docker build -t ${IMAGE_NAME}:${IMAGE_TAG} -f Dockerfile .
if [ $? -eq 0 ]; then
    echo -e "${GREEN}✓ Docker image built successfully${NC}"
else
    echo -e "${RED}✗ Docker build failed${NC}"
    exit 1
fi
echo ""

# Step 2: Tag image for ACR
echo -e "${YELLOW}[2/6] Tagging image for Azure Container Registry...${NC}"
REGISTRY_URL="${REGISTRY_NAME}.azurecr.io"
ACR_IMAGE="${REGISTRY_URL}/${IMAGE_NAME}:${IMAGE_TAG}"
docker tag ${IMAGE_NAME}:${IMAGE_TAG} ${ACR_IMAGE}
echo -e "${GREEN}✓ Image tagged as ${ACR_IMAGE}${NC}"
echo ""

# Step 3: Login to ACR
echo -e "${YELLOW}[3/6] Logging in to Azure Container Registry...${NC}"
az acr login --name ${REGISTRY_NAME}
if [ $? -eq 0 ]; then
    echo -e "${GREEN}✓ Successfully logged in to ACR${NC}"
else
    echo -e "${RED}✗ ACR login failed${NC}"
    exit 1
fi
echo ""

# Step 4: Push image to ACR
echo -e "${YELLOW}[4/6] Pushing image to Azure Container Registry...${NC}"
docker push ${ACR_IMAGE}
if [ $? -eq 0 ]; then
    echo -e "${GREEN}✓ Image pushed to ACR${NC}"
else
    echo -e "${RED}✗ Failed to push image to ACR${NC}"
    exit 1
fi
echo ""

# Step 5: Get AKS credentials
echo -e "${YELLOW}[5/6] Configuring kubectl...${NC}"
az aks get-credentials \
    --resource-group ${RESOURCE_GROUP} \
    --name ${AKS_CLUSTER} \
    --overwrite-existing
if [ $? -eq 0 ]; then
    echo -e "${GREEN}✓ kubectl configured${NC}"
else
    echo -e "${RED}✗ Failed to configure kubectl${NC}"
    exit 1
fi
echo ""

# Step 6: Deploy to AKS
echo -e "${YELLOW}[6/6] Deploying to AKS...${NC}"

# Create namespace if it doesn't exist
kubectl create namespace ${NAMESPACE} --dry-run=client -o yaml | kubectl apply -f -
echo -e "${GREEN}✓ Namespace ${NAMESPACE} ready${NC}"

# Apply Kubernetes manifests
echo "Applying configuration..."
kubectl apply -f k8s/config.yaml -n ${NAMESPACE}
echo "Applying deployment..."
kubectl apply -f k8s/deployment.yaml -n ${NAMESPACE}
echo "Applying service..."
kubectl apply -f k8s/service.yaml -n ${NAMESPACE}
echo "Applying ingress..."
kubectl apply -f k8s/ingress.yaml -n ${NAMESPACE}

# Update image in deployment
echo "Updating deployment with new image..."
kubectl set image deployment/calengine-api \
    calengine-api=${ACR_IMAGE} \
    -n ${NAMESPACE}

# Wait for deployment to be ready
echo -e "${YELLOW}Waiting for deployment to be ready...${NC}"
kubectl rollout status deployment/calengine-api -n ${NAMESPACE} --timeout=5m

if [ $? -eq 0 ]; then
    echo -e "${GREEN}✓ Deployment successful${NC}"
else
    echo -e "${RED}✗ Deployment failed or timed out${NC}"
    exit 1
fi
echo ""

# Display deployment info
echo -e "${GREEN}Deployment Summary:${NC}"
echo "Namespace: ${NAMESPACE}"
echo "Cluster: ${AKS_CLUSTER}"
echo "Image: ${ACR_IMAGE}"
echo ""
echo -e "${YELLOW}Pod Status:${NC}"
kubectl get pods -n ${NAMESPACE} -l app=calengine
echo ""
echo -e "${YELLOW}Service Info:${NC}"
kubectl get svc calengine-api -n ${NAMESPACE}
echo ""
echo -e "${GREEN}Deployment complete!${NC}"
