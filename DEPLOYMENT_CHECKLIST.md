# ✅ Checklist Deploy lên Azure App Service

## 📋 Bước 1: Chuẩn bị trước khi deploy

### 1.1. Kiểm tra build local
- [ ] Mở solution trong Visual Studio 2022
- [ ] Build solution (Ctrl+Shift+B) - đảm bảo không có lỗi
- [ ] Chạy thử local (F5) - đảm bảo app chạy được
- [ ] Kiểm tra file MockData có tồn tại:
  - `src/edu_mul_agents.ApplicationCore/MockData/parents.json`
  - `src/edu_mul_agents.ApplicationCore/MockData/parent-student-mapping.json`

### 1.2. Chuẩn bị thông tin Azure
- [ ] Có Azure Subscription active
- [ ] Có quyền tạo App Service
- [ ] Ghi lại các thông tin sau từ `appsettings.json`:
  - `AzureAd:TenantId`: `c1615765-f41e-4561-82d1-0af24e6637e5`
  - `AzureAd:ClientId`: `1c570bee-0b33-40c9-a16d-49931bb84181`
  - `AzureAd:ClientSecret`: *(tạo secret mới trong Entra ID → Certificates & secrets; không lưu trong repo)*
  - `AzureOpenAIRealtime:Endpoint`: `wss://quang-ngo-ttn-resource.openai.azure.com/openai/realtime`
  - `AzureOpenAIRealtime:DeploymentName`: `gpt-realtime-mini`
  - `AzureOpenAIRealtime:ApiKey`: (đã có trong file)
  - `AzureOpenAIAdvice:Endpoint`: `https://naml-mjifmlbu-francecentral.cognitiveservices.azure.com/`
  - `AzureOpenAIAdvice:DeploymentName`: `gpt-5-mini`
  - `AzureOpenAIAdvice:ApiKey`: **CẦN CẬP NHẬT** (hiện tại là `<your-api-key>`)

### 1.3. Cập nhật API Key còn thiếu
- [ ] Mở `src/edu_mul_agents.Web/appsettings.json`
- [ ] Cập nhật `AzureOpenAIAdvice:ApiKey` với API key thực tế
- [ ] **LƯU Ý**: Không commit API keys vào git (đã có trong .gitignore chưa?)

---

## 🚀 Bước 2: Deploy từ Visual Studio

### 2.1. Tạo Publish Profile
- [ ] Right-click project `edu_mul_agents.Web` → **Publish**
- [ ] Chọn **Azure** → **Azure App Service (Windows)**
- [ ] Chọn **Create new** hoặc chọn App Service có sẵn
- [ ] Nếu tạo mới:
  - **Name**: `edu-agents-app` (hoặc tên khác)
  - **Subscription**: Chọn subscription của bạn
  - **Resource Group**: Tạo mới hoặc chọn có sẵn
  - **Hosting Plan**: 
    - **Plan**: Tạo mới
    - **Location**: **Southeast Asia** (hoặc gần nhất)
    - **Pricing tier**: **Basic B1** (~$13/tháng) - **KHÔNG dùng Free F1** (giới hạn 60 phút CPU/ngày)
  - Click **Create**

### 2.2. Publish lần đầu
- [ ] Click **Publish** button
- [ ] Đợi build và upload hoàn tất
- [ ] Visual Studio sẽ mở browser với URL: `https://<your-app-name>.azurewebsites.net`

---

## ⚙️ Bước 3: Cấu hình Azure Portal (QUAN TRỌNG)

### 3.1. Bật Web Sockets và Session Affinity
- [ ] Vào Azure Portal → App Service → **Configuration** → **General settings**
- [ ] Tìm **Web sockets**: Bật **On** ✅
- [ ] Tìm **ARR affinity** (Session affinity): Bật **On** ✅
- [ ] Click **Save** → Đợi app restart

### 3.2. Cấu hình Application Settings
- [ ] Vào **Configuration** → **Application settings** → **+ New application setting**
- [ ] Thêm các settings sau (từ `appsettings.json`):

| Name | Value | Type |
|------|-------|------|
| `AzureAd__Instance` | `https://login.microsoftonline.com/` | String |
| `AzureAd__TenantId` | `c1615765-f41e-4561-82d1-0af24e6637e5` | String |
| `AzureAd__ClientId` | `1c570bee-0b33-40c9-a16d-49931bb84181` | String |
| `AzureAd__ClientSecret` | *(giá trị từ Entra app registration — không commit)* | String (sensitive) |
| `AzureAd__CallbackPath` | `/signin-oidc` | String |
| `AzureOpenAIRealtime__Endpoint` | `wss://quang-ngo-ttn-resource.openai.azure.com/openai/realtime` | String |
| `AzureOpenAIRealtime__DeploymentName` | `gpt-realtime-mini` | String |
| `AzureOpenAIRealtime__ApiKey` | (API key từ appsettings.json) | String (sensitive) |
| `AzureOpenAIRealtime__ApiVersion` | `2024-10-01-preview` | String |
| `AzureOpenAIAdvice__Endpoint` | `https://naml-mjifmlbu-francecentral.cognitiveservices.azure.com/` | String |
| `AzureOpenAIAdvice__DeploymentName` | `gpt-5-mini` | String |
| `AzureOpenAIAdvice__ApiKey` | (API key thực tế) | String (sensitive) |
| `Graph__BaseUrl` | `https://graph.microsoft.com/v1.0` | String |
| `Graph__Scopes` | `User.Read User.Read.All EduRoster.Read EduAssignments.Read` | String |

**LƯU Ý**: 
- Dùng `__` (double underscore) thay vì `:` trong Azure App Settings
- Đánh dấu các API keys là **sensitive** (checkbox "Deployment slot setting")

- [ ] Click **Save** → Đợi app restart

### 3.3. Cấu hình Redirect URI trong Entra ID
- [ ] Vào Azure Portal → **Microsoft Entra ID** → **App registrations**
- [ ] Tìm app với ClientId: `1c570bee-0b33-40c9-a16d-49931bb84181`
- [ ] Vào **Authentication** → **Redirect URIs**
- [ ] Thêm URI: `https://<your-app-name>.azurewebsites.net/signin-oidc`
- [ ] Click **Save**

---

## 🧪 Bước 4: Kiểm tra sau khi deploy

### 4.1. Test cơ bản
- [ ] Truy cập: `https://<your-app-name>.azurewebsites.net`
- [ ] Kiểm tra redirect đến Microsoft login
- [ ] Đăng nhập thành công
- [ ] Kiểm tra trang chính load được

### 4.2. Test chức năng
- [ ] Test voice mode (nếu có)
- [ ] Kiểm tra WebSocket connection (mở DevTools → Network → WS)
- [ ] Kiểm tra SignalR connection (nếu dùng)
- [ ] Test các chức năng chính của app

### 4.3. Kiểm tra logs nếu có lỗi
- [ ] Vào Azure Portal → App Service → **Log stream**
- [ ] Xem logs real-time để debug nếu có lỗi

---

## 💰 Bước 5: Cấu hình Budget (Tùy chọn nhưng khuyến nghị)

### 5.1. Tạo Budget Alert
- [ ] Azure Portal → **Resource Group** → **Cost Management** → **Budgets**
- [ ] Click **+ Add**
- [ ] **Amount**: `20` USD/tháng
- [ ] **Reset**: Monthly
- [ ] **Alert Thresholds**:
  - Actual 50%: Alert khi tiêu $10
  - Forecasted 80%: Alert khi dự đoán tiêu $16
- [ ] **Notifications**: Nhập email nhận cảnh báo
- [ ] Click **Create**

### 5.2. Tips tiết kiệm
- [ ] **Stop App Service** khi không dùng (Azure Portal → App Service → **Stop**)
- [ ] Dùng **Basic B1** thay vì Free F1 để đảm bảo SignalR hoạt động ổn định

---

## 🔄 Bước 6: Redeploy khi có thay đổi

### 6.1. Update code
- [ ] Sửa code trong Visual Studio
- [ ] Build và test local
- [ ] Right-click `edu_mul_agents.Web` → **Publish**
- [ ] Click **Publish** button
- [ ] Visual Studio sẽ chỉ upload files thay đổi (delta-publish)

### 6.2. Update Application Settings
- [ ] Nếu thay đổi config, vào Azure Portal → **Configuration** → **Application settings**
- [ ] Update values và **Save**

---

## 🛠️ Troubleshooting

### Lỗi thường gặp:

#### ❌ App load nhưng SignalR/WebSocket fail
- **Nguyên nhân**: Web sockets chưa bật
- **Giải pháp**: Azure Portal → Configuration → General settings → Bật **Web sockets** → Save

#### ❌ Login fail hoặc redirect loop
- **Nguyên nhân**: Redirect URI không khớp
- **Giải pháp**: Kiểm tra Redirect URI trong Entra ID App Registration khớp với App Service URL

#### ❌ Mock data không hiển thị
- **Nguyên nhân**: Files không được copy khi publish
- **Giải pháp**: Kiểm tra `.csproj` có rule `CopyToOutputDirectory` cho MockData files

#### ❌ API calls fail (OpenAI, Graph API)
- **Nguyên nhân**: API keys hoặc scopes sai
- **Giải pháp**: 
  - Kiểm tra Application Settings trong Azure Portal
  - Kiểm tra API keys có đúng không
  - Kiểm tra Graph API scopes có admin consent chưa

---

## 📝 Notes

- **URL App Service**: `https://<your-app-name>.azurewebsites.net`
- **Pricing**: Basic B1 ~$13/tháng (có thể stop khi không dùng)
- **Region**: Southeast Asia (hoặc gần nhất)
- **.NET Version**: .NET 10.0 (kiểm tra Azure App Service có support chưa)

---

## ✅ Hoàn thành

Sau khi hoàn thành tất cả các bước trên, app của bạn đã được deploy và sẵn sàng sử dụng!

**Lưu ý quan trọng**: 
- Không commit API keys vào git
- Cân nhắc dùng Azure Key Vault cho production
- Stop App Service khi không dùng để tiết kiệm chi phí
