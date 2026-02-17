#!/usr/bin/env pwsh

<#
.SYNOPSIS
    CalEngine AKS Deployment Script
.DESCRIPTION
    Builds Docker image, pushes to ACR, and deploys to AKS cluster
.PREREQUISITES
    - Docker CLI installed
    - Azure CLI (az) installed and logged in
    - kubectl installed and configured
    - Active AKS cluster
#>

param(
    [string]$RegistryName = "calengineacr",
    [string]$ResourceGroup = "calengine-rg",
    [string]$AksCluster = "calengine-aks",
    [string]$ImageTag = "latest",
    [string]$Namespace = "calengine"
)

$ErrorActionPreference = "Stop"
$ImageName = "calengine-api"

# Colors
$Green = @{ ForegroundColor = 'Green' }
$Yellow = @{ ForegroundColor = 'Yellow' }
$Red = @{ ForegroundColor = 'Red' }

Write-Host "CalEngine AKS Deployment" @Yellow
Write-Host "Registry: $RegistryName"
Write-Host "Cluster: $AksCluster"
Write-Host "Resource Group: $ResourceGroup"
Write-Host ""

try {
    # Step 1: Build Docker image
    Write-Host "[1/6] Building Docker image..." @Yellow
    docker build -t "${ImageName}:${ImageTag}" -f Dockerfile .
    Write-Host "✓ Docker image built successfully" @Green
    Write-Host ""

    # Step 2: Tag image for ACR
    Write-Host "[2/6] Tagging image for Azure Container Registry..." @Yellow
    $RegistryUrl = "$RegistryName.azurecr.io"
    $AcrImage = "$RegistryUrl/$($ImageName):$ImageTag"
    docker tag "${ImageName}:${ImageTag}" $AcrImage
    Write-Host "✓ Image tagged as $AcrImage" @Green
    Write-Host ""

    # Step 3: Login to ACR
    Write-Host "[3/6] Logging in to Azure Container Registry..." @Yellow
    az acr login --name $RegistryName
    Write-Host "✓ Successfully logged in to ACR" @Green
    Write-Host ""

    # Step 4: Push image to ACR
    Write-Host "[4/6] Pushing image to Azure Container Registry..." @Yellow
    docker push $AcrImage
    Write-Host "✓ Image pushed to ACR" @Green
    Write-Host ""

    # Step 5: Get AKS credentials
    Write-Host "[5/6] Configuring kubectl..." @Yellow
    az aks get-credentials `
        --resource-group $ResourceGroup `
        --name $AksCluster `
        --overwrite-existing
    Write-Host "✓ kubectl configured" @Green
    Write-Host ""

    # Step 6: Deploy to AKS
    Write-Host "[6/6] Deploying to AKS..." @Yellow
    
    # Create namespace
    kubectl create namespace $Namespace --dry-run=client -o yaml | kubectl apply -f -
    Write-Host "✓ Namespace $Namespace ready" @Green

    # Apply manifests
    Write-Host "Applying configuration..."
    kubectl apply -f k8s/config.yaml -n $Namespace
    
    Write-Host "Applying deployment..."
    kubectl apply -f k8s/deployment.yaml -n $Namespace
    
    Write-Host "Applying service..."
    kubectl apply -f k8s/service.yaml -n $Namespace
    
    Write-Host "Applying ingress..."
    kubectl apply -f k8s/ingress.yaml -n $Namespace

    # Update image
    Write-Host "Updating deployment with new image..."
    kubectl set image deployment/calengine-api `
        "calengine-api=$AcrImage" `
        -n $Namespace

    # Wait for deployment
    Write-Host "Waiting for deployment to be ready..." @Yellow
    kubectl rollout status deployment/calengine-api -n $Namespace --timeout=5m
    
    Write-Host "✓ Deployment successful" @Green
    Write-Host ""

    # Display info
    Write-Host "Deployment Summary:" @Green
    Write-Host "Namespace: $Namespace"
    Write-Host "Cluster: $AksCluster"
    Write-Host "Image: $AcrImage"
    Write-Host ""
    
    Write-Host "Pod Status:" @Yellow
    kubectl get pods -n $Namespace -l app=calengine
    
    Write-Host ""
    Write-Host "Service Info:" @Yellow
    kubectl get svc calengine-api -n $Namespace
    
    Write-Host ""
    Write-Host "Deployment complete!" @Green
}
catch {
    Write-Host "Error: $_" @Red
    exit 1
}
