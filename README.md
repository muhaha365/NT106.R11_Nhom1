# ChatApp.Nhom1 (NEXUS X)

Đồ án nhắn tin đa người dùng bằng **C# / .NET 10**, giao diện **WinForms**, giao tiếp **TCP** theo giao thức đóng khung JSON tùy biến, xác thực bằng **Firebase Authentication** (kèm xác minh email và đặt lại mật khẩu) và lưu trữ dữ liệu bằng **Cloud Firestore**.

Tài liệu liên quan gồm [báo cáo kiến trúc](docs/bao-cao-kien-truc.vi.md), [biên bản kiểm thử](docs/kiem-thu-nghiem-thu.vi.md), [kịch bản demo và phản biện](docs/demo-va-phan-bien.vi.md) và [đánh giá & đề xuất nâng cấp](docs/danh-gia-va-de-xuat-nang-cap-2026-12-16.vi.md). Trạng thái dưới đây được đối chiếu trực tiếp với mã nguồn tại ngày **16/12/2026**.

## 1. Kiến trúc ứng dụng

Solution [ChatApp.Nhom1.slnx](ChatApp.Nhom1.slnx) gồm ba project:

| Project | Framework | Trách nhiệm |
|---|---|---|
| [ChatApp.Client](ChatApp.Client/ChatApp.Client.csproj) | `net10.0-windows` | Giao diện WinForms (Đăng nhập/Đăng ký/Xác minh email, Bạn bè, Chat 1-1, Chat nhóm, Truyền tệp, Thông báo), gọi Firebase REST qua HTTPS và giao tiếp TCP với server |
| [ChatApp.Server](ChatApp.Server/ChatApp.Server.csproj) | `net10.0` | Nhận nhiều kết nối TCP bất đồng bộ, xác minh Firebase ID token, quản lý phiên & presence, xử lý nghiệp vụ bạn bè/nhóm/tin nhắn trên Firestore, relay tín hiệu typing/seen và chunk tệp |
| [ChatApp.Shared](ChatApp.Shared/ChatApp.Shared.csproj) | `net10.0` | `Packet`, `PacketIO` và toàn bộ DTO giao thức dùng chung giữa Client và Server |

Client và Server đều tham chiếu `ChatApp.Shared`; `ChatApp.Shared` không tham chiếu ngược lại. Server sử dụng `FirebaseAdmin 3.7.0` và `Google.Cloud.Firestore 4.6.0`.

```mermaid
flowchart LR
    subgraph CLIENT["ChatApp.Client - WinForms"]
        Forms["LoginForm / RegisterForm / EmailVerificationForm / MainForm"]
        Panels["FriendsPanel / DirectChatPanel / GroupChatPanel / NotificationCenter"]
        AuthClient["FirebaseAuthClient"]
        Protocol["ProtocolClient"]
        Conn["ClientConnection + PacketIO"]
        Forms --> Panels
        Forms --> AuthClient
        Forms --> Protocol
        Panels --> Protocol
        Protocol <--> Conn
    end

    subgraph SERVER["ChatApp.Server - Console"]
        Session["ConnectedClient + PacketIO"]
        Server["ChatServer + ChatServer.Extras"]
        Admin["Firebase Admin SDK"]
        DB["Database"]
        Session <--> Server
        Server --> Admin
        Server --> DB
    end

    Auth["Firebase Authentication"]
    Store["Cloud Firestore"]
    Shared["ChatApp.Shared: Packet, PacketIO, Contracts"]

    AuthClient <-->|"HTTPS: signUp / signIn / verify / reset"| Auth
    Conn <-->|"TCP: 127.0.0.1:5000"| Session
    Admin -->|"VerifyIdTokenAsync(checkRevoked) / GetUserAsync"| Auth
    DB <-->|"Transaction & truy vấn"| Store
    Shared -.-> Protocol
    Shared -.-> Conn
    Shared -.-> Session
    Shared -.-> Server
```

Client không truy cập Cloud Firestore trực tiếp: mọi thao tác nghiệp vụ (bạn bè, nhóm, gửi/tải tin nhắn, trạng thái online, truyền tệp) đều đi qua `ChatServer` trên kết nối TCP đã xác thực.

## 2. Các thành phần chính trong source

| File / thành phần | Vai trò |
|---|---|
| [Client/Program.cs](ChatApp.Client/Program.cs) | Khởi động WinForms với `LoginForm` |
| [LoginForm.cs](ChatApp.Client/Forms/LoginForm.cs) / [RegisterForm.cs](ChatApp.Client/Forms/RegisterForm.cs) / [EmailVerificationForm.cs](ChatApp.Client/Forms/EmailVerificationForm.cs) | Đăng ký, xác minh email, quên mật khẩu, đăng nhập Firebase và xác thực phiên TCP |
| [FirebaseAuthClient.cs](ChatApp.Client/FirebaseAuthClient.cs) / [AuthMessages.cs](ChatApp.Client/AuthMessages.cs) | Gọi Firebase Auth REST API (`signUp`, `signInWithPassword`, `lookup`, `sendOobCode`) và ánh xạ mã lỗi sang tiếng Việt |
| [ProtocolClient.cs](ChatApp.Client/ProtocolClient.cs) / [ClientConnection.cs](ChatApp.Client/ClientConnection.cs) | Quản lý socket TCP, ghép cặp `RequestId` bất đồng bộ (timeout mặc định 10s), đẩy event realtime về UI và báo mất kết nối |
| [MainForm.cs](ChatApp.Client/Forms/MainForm.cs) | Sở hữu phiên đã đăng nhập, chạy heartbeat 15s (`system.ping.request`), điều phối các tab chat, thông báo `NotifyIcon` và `NotificationCenter` |
| [FriendsPanel.cs](ChatApp.Client/Controls/FriendsPanel.cs) | Tìm kiếm người dùng, gửi/chấp nhận/từ chối/xóa bạn bè, hiển thị online/offline và badge chưa đọc |
| [DirectChatPanel.cs](ChatApp.Client/Controls/DirectChatPanel.cs) / [DirectChatPanel.Extras.cs](ChatApp.Client/Controls/DirectChatPanel.Extras.cs) / [DirectFileTransfer.cs](ChatApp.Client/Controls/DirectFileTransfer.cs) | Chat 1-1 lưu lịch sử phân trang, emoji, tín hiệu đang nhập (`typing`/`stopped`) & đã xem (`seen`), gửi/nhận tệp 64KB/chunk kiểm tra SHA-256 |
| [GroupChatPanel.cs](ChatApp.Client/Controls/GroupChatPanel.cs) / [CreateGroupDialog.cs](ChatApp.Client/Forms/CreateGroupDialog.cs) / [GroupMembersDialog.cs](ChatApp.Client/Forms/GroupMembersDialog.cs) | Tạo nhóm (tối đa 20 thành viên), quản lý thành viên, chat nhóm realtime và phân trang lịch sử |
| [ReadStateStore.cs](ChatApp.Client/ReadStateStore.cs) | Lưu ID tin nhắn đọc gần nhất theo tài khoản ở máy cục bộ để đánh dấu tin chưa đọc |
| [Server/Program.cs](ChatApp.Server/Program.cs) | Đọc cấu hình môi trường, kiểm tra đọc/ghi Firestore, khởi tạo Firebase Admin SDK và chạy `ChatServer` |
| [ChatServer.cs](ChatApp.Server/ChatServer.cs) / [ChatServer.Extras.cs](ChatApp.Server/ChatServer.Extras.cs) / [ConnectedClient.cs](ChatApp.Server/ConnectedClient.cs) | Lắng nghe TCP, quản lý phiên online (1 kết nối/user, read timeout 60s), định tuyến toàn bộ request/event nghiệp vụ và relay tín hiệu/tệp |
| [Database.cs](ChatApp.Server/Database.cs) | Truy cập Firestore bằng transaction cho hồ sơ, bạn bè, nhóm và tin nhắn |
| [Packet.cs](ChatApp.Shared/Packet.cs) / [PacketIO.cs](ChatApp.Shared/PacketIO.cs) / `Contracts/*.cs` | Khung gói TCP 4-byte Big-Endian + JSON UTF-8 (tối đa 1 MiB) và DTO dùng chung |

## 3. Giao thức TCP & Các luồng đã triển khai

Mỗi gói tin trên TCP sử dụng khung:

```text
[4 byte độ dài JSON (Big-Endian)] [JSON UTF-8]
```

- Envelope: `Version` (`1`), `Type`, `RequestId` (GUID bắt buộc cho `.request`, `null` cho `.event`), `Payload`.
- Giới hạn kích thước gói JSON: **1 MiB**. `PacketIO` khóa ghi bằng `SemaphoreSlim` để tránh xen byte khi nhiều luồng gửi song song.
- Phản hồi chuẩn: `{ Success, Data, Error }` với `Error = { Code, Message }`.

### Danh sách nhóm gói tin hoạt động giữa Client và Server

| Nhóm chức năng | Request / Response | Realtime Event |
|---|---|---|
| Hệ thống & Giữ kết nối | `system.ping.request` | — |
| Xác thực & Phiên | `auth.firebase.request`, `auth.logout.request` | `presence.changed.event` |
| Người dùng & Bạn bè | `user.search.request`, `friend.add.request`, `friend.list.request`, `friend.respond.request`, `friend.remove.request` | `friend.changed.event` |
| Nhóm chat | `group.create.request`, `group.list.request`, `group.members.request`, `group.member.add.request`, `group.member.remove.request` | `group.changed.event` |
| Nhắn tin & Lịch sử | `chat.send.request`, `chat.history.request` | `chat.message.event` |
| Tín hiệu & Truyền tệp 1-1 | `chat.signal.request`, `file.chunk.request`, `file.receipt.request` | `chat.signal.event`, `file.chunk.event`, `file.receipt.event` |
| Chat chung demo | Gói `chat` (legacy broadcast) | `chat` |

## 4. Dữ liệu trên Cloud Firestore

| Collection / Document | Vai trò |
|---|---|
| `diagnostics/server-connection` | Kiểm tra kết nối đọc/ghi Firestore khi khởi động server |
| `authUsers/{escapedUid}` | Ánh xạ Firebase UID sang `UserId` số nguyên |
| `users/{id}` | Hồ sơ người dùng (`Id`, `FirebaseUid`, `Username`, `DisplayName`, `CreatedAt`) |
| `usernames/{normalizedName}` | Đảm bảo username duy nhất (3–20 ký tự chữ/số/`_`) |
| `friendship/{minId}_{maxId}` | Quan hệ bạn bè (`UserInvite`, `UserReceive`, `Status`: `Pending`/`Accepted`, `CreatedAt`) |
| `groups/{id}` | Thông tin nhóm (`Id`, `GroupName`, `CreatedBy`, `CreatedAt`, `MemberIds`) |
| `messages/{id}` | Tin nhắn 1-1 và nhóm (`Id`, `ConversationKey`, `SenderId`, `ReceiverId`, `GroupId`, `Content`, `SendTime`) |
| `counters/{users\|groups\|messages}` | Bộ đếm ID tăng dần trong transaction |

## 5. Trạng thái triển khai & Giới hạn hiện tại

| Chức năng | Trạng thái |
|---|---|
| Đăng ký, xác minh email, quên mật khẩu, đăng nhập Firebase + hoàn tất hồ sơ | Hoàn thành |
| Quản lý phiên (1 kết nối/user, kiểm tra hạn token, heartbeat 15s / timeout 60s) | Hoàn thành |
| Tìm kiếm người dùng, kết bạn, chấp nhận/từ chối/xóa bạn, presence online/offline | Hoàn thành |
| Tạo nhóm, danh sách nhóm, xem/thêm/xóa thành viên (tối đa 20 người) | Hoàn thành |
| Chat 1-1 & Chat nhóm lưu Firestore, phân trang lịch sử, thông báo chưa đọc & BalloonTip | Hoàn thành |
| Trạng thái đang nhập (`typing`/`stopped`), đã xem (`seen`), gửi/nhận tệp 1-1 (tối đa 16 MB, chunk 64 KB, SHA-256) | Hoàn thành |
| Mã hóa đường truyền TCP bằng TLS (`SslStream`) & chạy đa máy LAN | Chưa triển khai (đang dùng `NetworkStream` trên `127.0.0.1:5000`) |
| Tự làm mới Firebase token (`auth.refresh.request`) trước khi hết hạn 1 giờ | Chưa triển khai |
| Rate limiting / Admin Console / Đa thiết bị / Thu hồi & sửa tin nhắn | Xem lộ trình nâng cấp trong [docs/danh-gia-va-de-xuat-nang-cap-2026-12-16.vi.md](docs/danh-gia-va-de-xuat-nang-cap-2026-12-16.vi.md) |

## 6. Cấu hình và chạy

Yêu cầu **Windows** với **.NET 10 SDK**, project Firebase đã bật **Email/Password**, **Cloud Firestore** và file service account JSON đặt ngoài repository.

| Biến môi trường | Tiến trình sử dụng | Ý nghĩa |
|---|---|---|
| `FIREBASE_PROJECT_ID` | Server | Project ID dùng cho Firestore và Firebase Admin SDK |
| `GOOGLE_APPLICATION_CREDENTIALS` | Server | Đường dẫn tới file JSON service account (lưu ý encoding UTF-8 nếu đường dẫn có dấu tiếng Việt) |
| `FIREBASE_WEB_API_KEY` | Client | Web API Key của cùng project Firebase |

Build toàn bộ solution:

```powershell
dotnet build .\ChatApp.Nhom1.slnx
```

Chạy Server (Terminal 1):

```powershell
$env:FIREBASE_PROJECT_ID = "YOUR_FIREBASE_PROJECT_ID"
$env:GOOGLE_APPLICATION_CREDENTIALS = "C:\duong-dan\firebase-service-account.json"
dotnet run --project .\ChatApp.Server\ChatApp.Server.csproj
```

Chạy Client (Terminal 2 — có thể mở nhiều tiến trình với các tài khoản khác nhau để kiểm thử realtime):

```powershell
$env:FIREBASE_WEB_API_KEY = "YOUR_FIREBASE_WEB_API_KEY"
dotnet run --project .\ChatApp.Client\ChatApp.Client.csproj
```

Đợi server báo `Server đang chờ tại 127.0.0.1: 5000`, sau đó đăng ký/đăng nhập từ `LoginForm`. Nhấn `Ctrl+C` tại cửa sổ server để dừng gọn.

> Lưu ý: Không commit file service account JSON, mật khẩu hoặc token vào Git. Các file SQL trong `database/` là tài liệu tham khảo cấu trúc dữ liệu cũ và không còn được Server sử dụng khi đã chuyển sang Cloud Firestore.

## 7. Tài liệu liên quan

- [Đánh giá hiện trạng & đề xuất nâng cấp (16/12/2026)](docs/danh-gia-va-de-xuat-nang-cap-2026-12-16.vi.md)
- [Hướng dẫn triển khai Firebase Authentication](docs/xac-thuc-firebase-giua-ky.vi.md)
- [Thiết kế và tích hợp Cloud Firestore](docs/tich-hop-firebase.vi.md)
- [Đặc tả protocol](docs/protocol.md), [JSON Schema](docs/protocol.schema.json), [gói mẫu](docs/protocol.examples.jsonl)
- [UI bạn bè và nhóm](docs/friends-and-groups.md)
