# Deployment Guide: Azure App Service

This document provides a step-by-step guide for deploying the **edu-agents** application to Azure App Service.

## 📋 Prerequisites

- **Azure Subscription**: An active Azure account.
- **Visual Studio 2022**: With the "ASP.NET and web development" workload.
- **Microsoft Entra ID Tenant**: Configured for authentication (see [03-auth-and-identity.md](file:///d:/AProjects/edu-agents/docs/03-auth-and-identity.md)).
- **Permissions**: Admin consent for required Graph API permissions (Application permissions).

## 🚀 Deployment Process (A-Z)

### 1. Build and Test Locally
Ensure the solution builds without errors and mock data loads correctly.
- Verify `MockData/*.json` exists in `edu_mul_agents.ApplicationCore/MockData`.
- Run the app locally and verify Parent/Student mapping works.

### 2. Initial Publish from Visual Studio
1. Right-click the **`edu_mul_agents.Web`** project -> **Publish**.
2. **Target**: Azure -> Azure App Service (Windows).
3. **App Service Instance**:
   - Create new or select existing.
   - **Recommended Tier**: Basic (B1) or higher. (Free F1 is limited to 60 CPU minutes/day).
   - **Region**: Southeast Asia.
4. Click **Publish**. This will build the project in `Release` mode and upload files.

### 3. Essential Azure Portal Configuration
After the first host, you **MUST** configure these settings in the Azure Portal:

| Category | Setting | Value | Why? |
|----------|---------|-------|------|
| **Deployment** | Web sockets | **On** | Required for Blazor Server (SignalR). |
| **Deployment** | Session affinity | **On** | Required for stateful Blazor Server sessions. |
| **Authentication** | Redirect URIs | Add your `.azurewebsites.net` URL | Allow Entra ID to redirect back to the app. |

### 4. Application Settings
Go to **App Service -> Configuration -> Application settings** and add/verify:
- `AzureAd:ClientId`
- `AzureAd:TenantId`
- `AzureAd:ClientSecret` (stored in Key Vault or App Service entry)
- `Graph:Scopes` (ensure they match `User.Read User.Read.All EduRoster.Read EduAssignments.Read`)

## 🔄 Redeployment (Updates)

To update the application after making changes:
1. Open the **Publish** tab in Visual Studio (or right-click `Web` -> Publish).
2. Click the **Publish** button again.
3. Visual Studio will only upload modified files (delta-publish), making it faster.

## 🛠️ Troubleshooting

- **App loads but SignalR fails**: Check if **Web sockets** are enabled in Azure Portal.
- **Mock data not showing**: Verify `ApplicationCore.csproj` includes the `CopyToOutputDirectory` rule for `MockData/*.json`.
- **Login fails**: Verify the Redirect URI in Entra ID App Registration exactly matches the App Service URL.

## 💰 Cost Management & Spending Alerts

Thiết lập Budget ngay sau khi tạo Resource Group để kiểm soát chi phí.

### Cấu hình Budget (Cấp Resource Group)
1. Azure Portal -> **Resource Group** -> **Cost Management** -> **Budgets** -> **+ Add**.
2. **Amount**: Vd `20` USD/tháng. Reset: `Monthly`.
3. **Alert Thresholds**:
    - **Actual 50%**: Thông báo khi tiêu hết $10.
    - **Forecasted 80%**: (**Quan trọng**) Cảnh báo khi dự đoán sẽ tiêu quá $16.
4. **Notifications**: Nhập Email nhận cảnh báo.

### Tips tiết kiệm
- **Stop app**: Dừng App Service khi không dùng để ngừng tính phí Compute.
- **Tier**: Dùng Basic (B1) (~$13/tháng) thay vì Free (F1) để SignalR hoạt động ổn định nhất.
