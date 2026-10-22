# Chạy backend bằng Aspire AppHost

AppHost khởi chạy 7 ứng dụng và infrastructure local. **Không chạy Docker Compose song song** vì dùng cùng host ports.
Nếu muốn Compose quản lý infrastructure và chạy từng host để debug, xem [hướng dẫn Docker Compose](../README.docker.md).
Các lệnh PowerShell bên dưới chạy từ thư mục gốc repository.

## 1. Chuẩn bị

- .NET 10 SDK và Docker Desktop đang chạy (Linux containers).
- Cấp đủ RAM/disk cho SQL Server, PostgreSQL, MongoDB, Redis, RabbitMQ và Kafka.
- Nếu chưa trust HTTPS development certificate: `dotnet dev-certs https --trust`.
- Giữ cấu hình riêng của từng service (JWT, Supabase, SMTP, Gemini...) trong environment/User Secrets như trước. AppHost chỉ cấp connections infrastructure; không thay thế secrets cho dịch vụ bên ngoài.

Nếu đang chạy infrastructure từ Compose, dừng trước để tránh chiếm port:

```powershell
docker compose -f MechKey\docker-compose.yml down
```

Lệnh này không xóa volume khi không truyền `-v`. AppHost sử dụng volume riêng, không tự import dữ liệu Compose hoặc database cũ.
Theo chiều ngược lại, trước khi chuyển sang Compose, dừng các persistent containers AppHost qua Docker Desktop; chỉ dừng tiến trình AppHost chưa chắc giải phóng port.
Appsettings development hiện có defaults dành cho Compose; khi chạy AppHost, environment được Aspire inject sẽ ghi đè các defaults này. Xóa connection overrides Compose đã set thủ công trong terminal trước khi đổi chế độ.

## 2. Thiết lập parameters

Chạy một lần, thay toàn bộ giá trị placeholder bằng thông tin local của bạn. Không đưa password thật vào file được commit.
Password SQL Server phải đáp ứng chính sách độ mạnh của SQL Server.

```powershell
dotnet user-secrets set "Parameters:postgres-password" "<postgres-password>" --project MechKey\MechKey.AppHost
dotnet user-secrets set "Parameters:mongo-username" "mechkeyadmin" --project MechKey\MechKey.AppHost
dotnet user-secrets set "Parameters:mongo-password" "<mongo-password>" --project MechKey\MechKey.AppHost
dotnet user-secrets set "Parameters:sql-password" "<strong-sql-password>" --project MechKey\MechKey.AppHost
dotnet user-secrets set "Parameters:redis-password" "<redis-password>" --project MechKey\MechKey.AppHost
dotnet user-secrets set "Parameters:rabbit-username" "mechkey" --project MechKey\MechKey.AppHost
dotnet user-secrets set "Parameters:rabbit-password" "<rabbit-password>" --project MechKey\MechKey.AppHost
```

Có thể dùng environment variables tương ứng, ví dụ `Parameters__postgres-password`.
User Secrets là cấu hình development, không phải secret vault cho production.
Với database đã có dữ liệu trong volume, đổi parameter không tự đổi password tài khoản hiện hữu; cần đổi password trong database hoặc dùng volume local mới một cách có chủ đích.

## 3. Khởi chạy

```powershell
dotnet run --project MechKey\MechKey.AppHost
```

Mở URL dashboard được in trong terminal để xem resources, health và logs.
WebAPI/MVC đợi SQL Server, Redis và RabbitMQ; Order đợi PostgreSQL, MongoDB và RabbitMQ; Notification đợi MongoDB và RabbitMQ.
`WaitFor` chờ resource healthy, không xác nhận schema nghiệp vụ đã được tạo.

### Resources và ports

| Resource | Host port | Dữ liệu |
|---|---:|---|
| SQL Server | 1433 | `mechkeyshop` dùng chung WebAPI/MVC |
| PostgreSQL | 5432 | `ordersdb` event store |
| MongoDB | 27017 | `ordersread` và `notificationdb` tách riêng |
| Redis | 6379 | Cache có password, persistence và volume |
| RabbitMQ | 5672 | Broker dùng chung |
| RabbitMQ management | 15672 | UI đăng nhập bằng rabbit parameters |
| Kafka | 9092 | Giữ infrastructure hiện có; chưa có service sử dụng |
| Kafka UI | 9100 | UI Kafka |

Resources dùng persistent lifetime và data volumes, có thể tiếp tục chạy sau khi dừng AppHost. Không xóa volume nếu cần giữ dữ liệu.
Nếu port đã bị một container hoặc process khác chiếm, dừng process đó hoặc chỉnh port tương ứng trong `Program.cs`.

### Connections được inject

| Ứng dụng | Configuration |
|---|---|
| WebAPI, MVC | `ConnectionStrings:DefaultConnection` (SQL), `ConnectionStrings:Redis`, `ConnectionStrings:rabbitmq` |
| Order | `ConnectionStrings:DefaultConnection` (PostgreSQL), `MongoSettings:ConnectionString`, `MongoSettings:Database=ordersread`, `ConnectionStrings:rabbitmq` |
| Notification | `MongoSettings:ConnectionString`, `MongoSettings:Database=notificationdb`, `ConnectionStrings:rabbitmq` |
| Gateway, Invoice, GenAI | Không gắn database không được sử dụng |

Aspire cung cấp endpoints/credentials qua environment variables, ghi đè appsettings và User Secrets của service.
Mongo dùng connection tới server để xác thực root user và chọn database riêng qua `MongoSettings:Database`.
Không copy password/connection string từ dashboard vào source control.
Hai Redis clients dùng chung `ConnectionStrings:Redis`.
MassTransit ưu tiên `ConnectionStrings:rabbitmq`; khi chạy service độc lập mà thiếu key này, giữ fallback local `amqp://guest:guest@localhost:5672/`. Với broker có credentials khác phải cung cấp key này.

## 4. Khởi tạo schema cho database mới

AppHost tạo resource database nhưng không tự chạy migration, seed dữ liệu hay sửa schema đang tồn tại.
MongoDB tạo database/collections khi ghi dữ liệu lần đầu, nên database rỗng có thể chưa xuất hiện trong công cụ quản trị.

### SQL Server

Lấy connection SQL Server từ resource `mechkeyshop` trên dashboard (endpoint dành cho host), sau đó áp dụng EF migrations hiện có. Cần cài công cụ `dotnet-ef` tương thích EF Core 10 trước.

```powershell
$env:ConnectionStrings__DefaultConnection = "<SQL Server connection string từ dashboard>"
try {
    dotnet ef database update --project MechKey\MechKey.Infrastructure --startup-project MechKey\MechKey.WebAPI --context ApplicationDbContext
}
finally {
    Remove-Item Env:ConnectionStrings__DefaultConnection
}
```

Startup project vẫn cần các cấu hình riêng mà WebAPI đang yêu cầu. Không chạy migration đồng thời từ cả WebAPI và MVC. Không có thay đổi tự động seed dữ liệu trong task này.

### PostgreSQL event store

Implementation `PostgresEventStore` dùng bảng `event_store`; AppHost chưa tự chạy initializer tạo bảng này.
Compose có script riêng tại `MechKey/docker/postgres/001-event-store.sql`, chỉ tự chạy trên volume PostgreSQL mới của Compose, không áp dụng cho volume AppHost.
Với database local mới, kết nối `ordersdb` bằng connection từ dashboard và chạy SQL sau qua PostgreSQL client:

```sql
CREATE TABLE IF NOT EXISTS event_store (
    id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    aggregate_id uuid NOT NULL,
    event_type text NOT NULL,
    data jsonb NOT NULL
);

CREATE INDEX IF NOT EXISTS ix_event_store_aggregate_id_id
    ON event_store (aggregate_id, id);
```

SQL này là schema tối thiểu theo các câu INSERT/SELECT hiện có, không phải migration nâng cấp schema cũ. Với database đã tồn tại, kiểm tra schema và sao lưu trước khi thay đổi.

## 5. Tự kiểm tra

Các lệnh dưới đây dành cho người vận hành tự chạy; chưa được thực thi trong quá trình triển khai này:

```powershell
dotnet build MechKey\MechKey.sln
dotnet run --project MechKey\MechKey.AppHost
# Tùy chọn chạy regression tests:
dotnet test MechKey\MechKey.sln
```

Trên dashboard, kiểm tra infrastructure healthy, 7 ứng dụng khởi chạy và logs không còn lỗi authentication/connection refused.
Sau khi tạo schema, thử luồng đọc catalog/cache và tạo order để kiểm tra SQL, PostgreSQL, MongoDB và RabbitMQ thực tế.
Gateway routing và các tích hợp SMTP/Supabase/Gemini vẫn phụ thuộc cấu hình riêng hiện có, không được tái cấu hình trong task này.
