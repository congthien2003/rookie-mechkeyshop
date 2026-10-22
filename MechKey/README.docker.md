# Backend local bằng Docker Compose

Compose chỉ chạy infrastructure; các ứng dụng .NET chạy trên host để debug.
Các lệnh PowerShell trong tài liệu chạy từ thư mục gốc repository.
Đây là cấu hình development, không dùng cho production.

## Chọn một trong hai chế độ

| Chế độ | Infrastructure | Ứng dụng |
|---|---|---|
| Compose | `MechKey/docker-compose.yml` | Chạy từng host bằng `dotnet run`/IDE |
| Aspire | AppHost tự tạo containers và inject connections | `dotnet run --project MechKey/MechKey.AppHost` |

**Không chạy hai chế độ đồng thời** vì dùng cùng host ports. AppHost có persistent containers: chỉ dừng tiến trình AppHost chưa chắc giải phóng port. Dừng đúng containers AppHost qua Docker Desktop trước khi chạy Compose; không xóa volumes.
Xem [hướng dẫn AppHost](MechKey.AppHost/README.md) khi dùng Aspire. Hai chế độ có dữ liệu/credentials riêng, không tự đồng bộ.

## 1. Chuẩn bị

- Docker Desktop đang chạy Linux containers, .NET 10 SDK.
- Dành đủ RAM/disk cho SQL Server, PostgreSQL, MongoDB, Redis, RabbitMQ và Kafka.
- Host ports 1433, 5432, 27017, 6379, 5672, 15672, 9092, 9100 phải trống.
- SQL Server image yêu cầu môi trường x86-64 được hỗ trợ; cấu hình này không dành cho ARM native.
- Nếu cần HTTPS development: `dotnet dev-certs https --trust`.

```powershell
Copy-Item MechKey/.env.example MechKey/.env
```

Nếu `.env` đã tồn tại, giữ nguyên hoặc merge thủ công, không ghi đè secrets đang dùng.
`.env` đã được gitignore; `.env.example` và defaults trong Compose/appsettings chỉ chứa credentials mẫu công khai cho local.

### Đang dùng Compose cũ có dữ liệu

Giữ cùng đường dẫn Compose/project name để tái sử dụng `redis_data` và `rabbitmq_data`. Không chạy `down -v`.
RabbitMQ lưu dữ liệu theo node name/hostname. Trước khi thay container cũ `rabbitmq`, lấy hostname:

```powershell
docker inspect rabbitmq --format '{{.Config.Hostname}}'
```

Đặt `RABBITMQ_HOSTNAME` trong `MechKey/.env` bằng kết quả đó để tái sử dụng node cũ. Nếu không còn container, sao lưu volume và xác định node name cũ trước khi tiếp tục; không đoán hoặc xóa dữ liệu. Volume mới dùng hostname `rabbitmq` mặc định.

Dừng stack Compose cũ trước khi khởi tạo lại:

```powershell
docker compose -f MechKey/docker-compose.yml down
```

Compose mới không dùng `container_name` cố định. Việc giữ volume không có nghĩa là đổi được password tài khoản đã tồn tại.

## 2. Khởi chạy infrastructure

```powershell
docker compose --env-file MechKey/.env -f MechKey/docker-compose.yml up -d
docker compose --env-file MechKey/.env -f MechKey/docker-compose.yml ps -a
```

Chờ các infrastructure healthy; `sqlserver-init` phải kết thúc với exit code 0. `up -d` không đảm bảo toàn bộ service đã sẵn sàng ngay khi lệnh trả về.
Kafka UI chỉ được khởi chạy khi Kafka healthy, không có healthcheck riêng.

| Resource | Endpoint từ host | Database/chức năng |
|---|---|---|
| SQL Server | `localhost,1433` | `mechkeyshop`, tài khoản `sa` |
| PostgreSQL | `localhost:5432` | `ordersdb`, tài khoản `postgres` |
| MongoDB | `localhost:27017` | `ordersread`, `notificationdb`, xác thực tại `admin` |
| Redis | `localhost:6379` | Password và AOF persistence |
| RabbitMQ | `amqp://localhost:5672/` | Broker chung |
| RabbitMQ UI | http://localhost:15672 | Credentials từ `.env`, mặc định `guest/guest` |
| Kafka | `localhost:9092` | Single-node KRaft, chưa có consumer trong code hiện tại |
| Kafka UI | http://localhost:9100 | Không authentication, chỉ bind loopback |

Các host ports chỉ bind `127.0.0.1`. Container vẫn dùng DNS service nội bộ khi cần; Kafka UI dùng `kafka:19092`, không dùng listener advertised `localhost:9092` dành cho host.
Kafka/RabbitMQ images được giữ ở phiên bản trong Compose để hạn chế nâng cấp ngoài phạm vi, không phải cấu hình hardened production.

## 3. Connections và secrets

`appsettings.Development.json` đã đồng bộ với các credentials local mặc định trong `.env.example`:

- WebAPI và MVC: `ConnectionStrings:DefaultConnection` (SQL), `ConnectionStrings:Redis`, `ConnectionStrings:rabbitmq`.
- Order: `ConnectionStrings:DefaultConnection` (PostgreSQL), `MongoSettings:ConnectionString`, `MongoSettings:Database=ordersread`, `ConnectionStrings:rabbitmq`.
- Notification: `MongoSettings:ConnectionString`, `MongoSettings:Database=notificationdb`, `ConnectionStrings:rabbitmq`.
- Invoice/Gateway/GenAI không được gắn database không sử dụng.

**Compose `.env` không cấu hình các tiến trình .NET trên host.** Nếu đổi credentials trong `.env`, phải override connection tương ứng bằng User Secrets của từng host (nếu có `UserSecretsId`) hoặc environment variables. User Secrets cũ có thể ghi đè giá trị mới trong appsettings; kiểm tra chúng nếu gặp lỗi login.

Ví dụ override trong terminal chạy WebAPI/MVC:

```powershell
$env:ConnectionStrings__DefaultConnection = "Server=localhost,1433;Database=mechkeyshop;User Id=sa;Password=<sql-password>;Encrypt=True;TrustServerCertificate=True"
$env:ConnectionStrings__Redis = "localhost:6379,password=<redis-password>"
$env:ConnectionStrings__rabbitmq = "amqp://<user>:<url-encoded-password>@localhost:5672/"
```

Order dùng PostgreSQL connection thay vì SQL Server. Mongo credentials có ký tự đặc biệt phải được URL-encode trong URI, luôn có `authSource=admin` khi dùng root user. Không dùng `http://` cho Redis.
Các environment variables tồn tại trong terminal sẽ được kế thừa khi chạy AppHost; xóa overrides cũ trước khi đổi chế độ.

Tất cả host vẫn cần cấu hình JWT/Supabase/SMTP/Gemini và các dịch vụ ngoài infrastructure theo code hiện tại.
Gemini API key đã bị loại khỏi file development: chủ sở hữu cần thu hồi/rotate key cũ vì xóa file không xóa lịch sử Git. Cấp key mới ở terminal chạy GenAI/AppHost, không lưu trong source:

```powershell
$env:GeminiConfig__ApiKey = "<new-key>"
```

Giữ cấu hình `GeminiConfig:BaseUrl` hợp lệ từ cấu hình riêng hiện có; task này không thay API tích hợp Gemini.

### Password và dữ liệu cũ

- Redis trước đây không có password: cấu hình mới bật password, các client cũ phải được cập nhật; AOF volume vẫn giữ nguyên.
- Mongo/PostgreSQL/RabbitMQ chỉ dùng credentials init cho dữ liệu mới. Thay `.env` không tự đổi tài khoản hiện hữu. SQL Server trên volume cũ cũng cần password thực tế phù hợp.
- Sao lưu trước khi thay đổi credentials/schema. Không xóa volume để chữa lỗi connection nếu cần dữ liệu.

## 4. Schema database

### SQL Server

`sqlserver-init` tạo `mechkeyshop` nếu chưa tồn tại, không tự chạy EF migrations hoặc seed dữ liệu. Sau khi initializer thành công, áp dụng migrations thủ công (cần công cụ `dotnet-ef` tương thích EF Core 10):

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
# Nếu thay credentials, set ConnectionStrings__DefaultConnection như phần trên.
dotnet ef database update --project MechKey/MechKey.Infrastructure --startup-project MechKey/MechKey.WebAPI --context ApplicationDbContext
```

Startup project vẫn cần các cấu hình riêng bắt buộc của WebAPI. Không chạy migration đồng thời từ WebAPI và MVC.
Initializer dùng `sqlcmd -b`, lỗi tạo database trả exit code khác 0; xem logs thay vì giả định database đã được tạo.

### PostgreSQL

Volume mới được khởi tạo `ordersdb` và chạy `docker/postgres/001-event-store.sql` để tạo bảng/index tối thiểu cho `PostgresEventStore`.
Với volume cũ, init script không tự chạy lại. Sau khi kiểm tra schema/sao lưu và bảo đảm `ordersdb` đã tồn tại, chạy thủ công:

```powershell
Get-Content -Raw MechKey/docker/postgres/001-event-store.sql | docker compose --env-file MechKey/.env -f MechKey/docker-compose.yml exec -T postgres psql -U postgres -d ordersdb -v ON_ERROR_STOP=1
```

`IF NOT EXISTS` không sửa cấu trúc bảng cũ; đây không phải migration nâng cấp schema.
MongoDB tạo database/collections khi ghi dữ liệu đầu tiên nên database rỗng có thể chưa xuất hiện trong UI quản trị.

## 5. Chạy các host

Sau khi infrastructure sẵn sàng và schema đã được tạo, chạy từng lệnh trong terminal riêng (hoặc cấu hình multiple startup projects trong IDE), dùng development launch profiles hiện có:

```powershell
dotnet run --project MechKey/MechKey.WebAPI
dotnet run --project MechKey/MechkeyShop
dotnet run --project MechKey/Services/Order.Service/Order.Api
dotnet run --project MechKey/Services/Notifcation.Service/Notifcation.Api
dotnet run --project MechKey/Services/Invoice.Service
dotnet run --project MechKey/Services/GenAI.Service
dotnet run --project MechKey/Yarp/Mechkey.Yarp
```

Chỉ các môi trường `Development` mới tự load `appsettings.Development.json`.
Nếu host không có launch profile đặt môi trường, set `$env:ASPNETCORE_ENVIRONMENT = "Development"` trước khi chạy.
Gateway giữ routing config hiện có, cần bảo đảm upstream URLs khớp ports launch profiles. Không chạy AppHost trong chế độ Compose này.

## 6. Tự kiểm tra và xử lý lỗi

Các lệnh dưới đây dành cho người dùng tự chạy; không được thực thi trong quá trình triển khai:

```powershell
docker compose --env-file MechKey/.env -f MechKey/docker-compose.yml config --quiet
docker compose --env-file MechKey/.env -f MechKey/docker-compose.yml ps -a
docker compose --env-file MechKey/.env -f MechKey/docker-compose.yml logs --tail 100 sqlserver sqlserver-init postgres mongo redis rabbitmq kafka kafka-ui
dotnet build MechKey/MechKey.sln
# Tùy chọn regression tests:
dotnet test MechKey/MechKey.sln
```

Không chia sẻ output `docker compose config` đầy đủ vì có thể chứa credentials.
Nghiệm thu bằng luồng đọc catalog/cache, tạo order, ghi MongoDB read model và nhận message qua RabbitMQ; kiểm tra Order/Notification dùng database riêng. Restart stack để kiểm tra persistence.

Nếu lỗi:
- Port bị chiếm: kiểm tra/dừng đúng process hoặc persistent container AppHost.
- SQL init failed: xem SQL health, password thật và logs `sqlserver-init`; chạy lại initializer sau khi sửa cấu hình.
- PostgreSQL thiếu bảng trên volume cũ: áp dụng script thủ công theo phần schema.
- Authentication failed: kiểm tra User Secrets/environment overrides và credentials thật trong volume; không chỉ đổi `.env`.
- RabbitMQ không thấy dữ liệu cũ: kiểm tra project/volume và hostname/node name cũ trước khi ghi dữ liệu mới.
- Kafka UI lỗi connection: dùng internal listener `kafka:19092`; host client dùng `localhost:9092`.

Dừng Compose trước khi chuyển về AppHost:

```powershell
docker compose --env-file MechKey/.env -f MechKey/docker-compose.yml down
```

Không dùng `-v` trừ khi chủ động muốn xóa dữ liệu. Trước khi chạy AppHost, xóa các connection overrides đã set trong terminal (nếu có), dùng parameters/User Secrets của AppHost theo tài liệu riêng.
