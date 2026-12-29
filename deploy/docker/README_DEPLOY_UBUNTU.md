# Hướng dẫn triển khai GameVault trên VPS Ubuntu 24.04 (2 vCPU / 4 GB RAM)

Kiến trúc **1 tên miền HTTPS duy nhất**:
- **Caddy 2** lắng nghe cổng `80`/`443` (tự động cấp & gia hạn SSL Let's Encrypt), phục vụ trực tiếp **Angular 21 SPA** và reverse proxy `/api/*`, `/hubs/*` (SignalR WebSocket), `/uploads/*` về container `webapi:8080`.
- **Backend .NET 10 (`webapi`)** chạy trong mạng nội bộ `gamevault_net`, tự động chạy 13 EF Core Migrations, seed `Roles` + `Categories` + tài khoản `Admin` đầu tiên khi khởi động.
- **SQL Server 2022 Express (`sqlserver`)** giới hạn `MSSQL_MEMORY_LIMIT_MB=1800` (tránh OOM trên VPS 4 GB RAM), **không mở cổng `1433` ra Internet**.

---

## Bước 1 — Chuẩn bị VPS Ubuntu 24.04 (Swap 2 GB + Tường lửa UFW)

SSH vào VPS bằng tài khoản có quyền `sudo`:

```bash
# 1. Tạo Swap 2 GB phòng hờ khi build Angular/.NET lần đầu trên VPS 4 GB RAM
sudo fallocate -l 2G /swapfile
sudo chmod 600 /swapfile
sudo mkswap /swapfile
sudo swapon /swapfile
echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab
free -h

# 2. Mở tường lửa UFW chỉ cho phép SSH (22) và Web (80, 443)
sudo ufw allow OpenSSH
sudo ufw allow 80/tcp
sudo ufw allow 443/tcp
sudo ufw allow 443/udp
sudo ufw --force enable
sudo ufw status
```

---

## Bước 2 — Cài đặt Docker Engine & Docker Compose Plugin

```bash
sudo apt-get update
sudo apt-get install -y ca-certificates curl git
sudo install -m 0755 -d /etc/apt/keyrings
sudo curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
sudo chmod a+r /etc/apt/keyrings/docker.asc

echo \
  "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu \
  $(. /etc/os-release && echo "$VERSION_CODENAME") stable" | \
  sudo tee /etc/apt/sources.list.d/docker.list > /dev/null

sudo apt-get update
sudo apt-get install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
sudo usermod -aG docker $USER
newgrp docker

docker --version
docker compose version
```

---

## Bước 3 — Trỏ tên miền (hoặc dùng `<IP>.sslip.io` miễn phí)

- **Cách 1 (Tên miền riêng):** Tạo bản ghi DNS `A` cho tên miền (ví dụ `gamevault.id.vn`) trỏ về IPv4 công khai của VPS.
- **Cách 2 (Chưa mua tên miền):** Dùng ngay `<IP_VPS>.sslip.io` (ví dụ `103.20.10.5.sslip.io`) — Caddy vẫn tự động cấp chứng chỉ HTTPS Let's Encrypt bình thường.

---

## Bước 4 — Clone mã nguồn & Cấu hình `.env`

```bash
git clone <URL_REPO_CUA_BAN> ~/gamevault
cd ~/gamevault

# Tạo file .env từ mẫu
cp deploy/docker/.env.example deploy/docker/.env
chmod 600 deploy/docker/.env

# Sinh khóa JWT ngẫu nhiên chuẩn Base64 (copy chuỗi này dán vào JWT_SIGNING_KEY)
openssl rand -base64 48

# Mở và điền đầy đủ thông tin thật
nano deploy/docker/.env
```

> **Lưu ý quan trọng khi điền `.env`:**
> - `APP_DOMAIN`: chỉ nhập hostname (ví dụ `gamevault.id.vn` hoặc `103.20.10.5.sslip.io`), **không** thêm `https://`.
> - `SA_PASSWORD` & `BOOTSTRAP_ADMIN_PASSWORD`: tối thiểu 8 ký tự, gồm chữ hoa, chữ thường, số và ký tự đặc biệt.
> - `AI_CHAT_PER_HOUR`: tối đa **`120`** (`AiOptions` sẽ từ chối khởi động nếu lớn hơn `120`).
> - `VNPAY_TMN_CODE` / `VNPAY_HASH_SECRET`: lấy từ cổng VNPay Sandbox; nếu đăng ký IPN trên trang VNPay, trỏ về `https://<APP_DOMAIN>/api/v1/payments/vnpay/ipn`.
> - `SMTP_*`: nếu dùng Gmail, bật xác minh 2 bước và tạo **App Password** (16 ký tự), giữ `SMTP_PORT=587` và `SMTP_ENABLE_SSL=true`.

---

## Bước 5 — Khởi chạy hệ thống

```bash
cd ~/gamevault
docker compose -f deploy/docker/docker-compose.yml --env-file deploy/docker/.env up -d --build
```

Theo dõi trạng thái container và log khởi động (chờ `sqlserver` và `webapi` chuyển sang `healthy`):

```bash
docker compose -f deploy/docker/docker-compose.yml ps
docker compose -f deploy/docker/docker-compose.yml logs -f webapi caddy
```

Kiểm tra nhanh health endpoint nội bộ & HTTPS:

```bash
curl -fsS https://<APP_DOMAIN>/api/v1/categories | head -c 200
```

> **Khuyến nghị sau lần đầu thêm game:** Đăng nhập bằng tài khoản Admin và gọi `POST /api/v1/ai/knowledge/reindex` (hoặc tạo/sửa game qua trang `/admin/games`) để nạp sẵn vector vào bảng `AiKnowledgeChunks`, giúp `InMemoryEmbeddingIndex` khởi động lạnh với **0 lượt gọi Gemini Embedding**.

---

## Bước 6 — Checklist kiểm thử 5 luồng chính sau khi lên sóng

1. **HTTPS & SPA Routing:** Mở `https://<APP_DOMAIN>`, chuyển qua `/store/games`, `/login`, `/register` và bấm **F5** trực tiếp trên route con → không lỗi 404, khóa xanh HTTPS hợp lệ.
2. **Admin & Quản trị Catalog:** Đăng nhập bằng `BOOTSTRAP_ADMIN_EMAIL`, vào `/admin/games` tạo thử 1 game miễn phí (`0 ₫`) + 1 game có phí (upload ảnh bìa `/uploads/games/...` và gói `.zip` mẫu), chuyển trạng thái `Published` và xác nhận hiển thị ở trang chủ.
3. **Thanh toán (Miễn phí / VNPay / Ví) & Hoàn tiền 48h:**
   - Đăng ký tài khoản User mới (xác nhận role `User` hoạt động, không lỗi 500).
   - Nhận game miễn phí → kiểm tra `/library` tải file `.zip` thành công & có thông báo ở `/notifications`.
   - Tạo yêu cầu nạp Ví ở `/wallet` → Admin duyệt tại `/admin/wallet/topups` → User mua game trả phí bằng Ví (hoặc VNPay Sandbox) → gửi **Yêu cầu hoàn tiền** ở `/orders` → Admin duyệt ở `/admin/refunds` và kiểm tra tiền hoàn về Ví + game gỡ khỏi Thư viện.
4. **Live Support Chat Realtime (SignalR):** Mở 2 trình duyệt (User ở `/support` và Admin ở `/admin/support`), nhắn tin qua lại → kiểm tra hiển thị tức thì (WebSocket `wss://`) và badge chưa đọc cập nhật chuẩn múi giờ `+07:00`.
5. **Trợ lý AI Hybrid RAG:** Mở khung **GameVault AI**, hỏi:
   - Câu Local/SQL 0-LLM: `"Game nào đang miễn phí?"`, `"Chính sách hoàn tiền thế nào?"`, `"so du vi cua nguoi dung khac"` (kiểm tra chặn riêng tư không dấu).
   - Câu ngữ nghĩa mở (Gemini `gemini-3.5-flash-lite` + `gemini-embedding-001`): `"Gợi ý game chơi nhẹ trên laptop văn phòng"` → trả lời tiếng Việt kèm citation hợp lệ.

---

## Lệnh vận hành nhanh

```bash
# Cập nhật code mới và rebuild không làm mất dữ liệu DB / ảnh / SSL
git pull
docker compose -f deploy/docker/docker-compose.yml --env-file deploy/docker/.env up -d --build

# Xem mức tiêu thụ RAM/CPU thực tế trên VPS
docker stats --no-stream

# Dừng hệ thống (vẫn giữ nguyên volumes dữ liệu)
docker compose -f deploy/docker/docker-compose.yml down
```

