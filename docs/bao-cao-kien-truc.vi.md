# Báo cáo kiến trúc ChatApp.Nhom1

_Môn NT106 · Nhóm 1 · Đối chiếu mã nguồn sau PR #35 và bản sửa nghiệm thu._

## Mục tiêu và phạm vi

ChatApp.Nhom1 là ứng dụng nhắn tin C#/.NET 10 trên Windows. Mục tiêu của đồ án là xây dựng giao thức ứng dụng trên TCP, quản lý nhiều kết nối và kết hợp truyền sự kiện trực tiếp với dữ liệu bền vững. Phạm vi bản này gồm xác thực email/mật khẩu có xác minh email, tìm người và kết bạn, tạo nhóm và quản lý thành viên, nhắn tin cá nhân/nhóm, lịch sử, trạng thái online, chỉ báo đang nhập/đã xem ở chat cá nhân và gửi tệp giữa hai người đang online. [Solution](../ChatApp.Nhom1.slnx) · [Kịch bản demo](demo-va-phan-bien.vi.md) · [Biên bản kiểm thử](kiem-thu-nghiem-thu.vi.md).

## Kiến trúc và giao diện

```mermaid
flowchart LR
    accTitle: Kiến trúc ChatApp Nhóm 1
    accDescr: Client WinForms gọi Firebase Auth qua HTTPS và ChatServer qua TCP. Server xác minh tài khoản qua Firebase Admin và truy cập Cloud Firestore qua lớp Database.
    ui["WinForms · Forms và Controls"] --> auth_client["FirebaseAuthClient"]
    ui --> protocol_client["ProtocolClient và ClientConnection"]
    auth_client <-->|HTTPS| auth["Firebase Authentication"]
    protocol_client <-->|TCP loopback| server["ChatServer và ConnectedClient"]
    server -->|Xác minh ID token| auth
    server <--> database["Database"]
    database <--> firestore["Cloud Firestore"]
    shared["Shared · Packet, PacketIO, DTO"] -.-> protocol_client
    shared -.-> server
```

| Thành phần | Trách nhiệm |
| --- | --- |
| `ChatApp.Client` | WinForms (`net10.0-windows`). `LoginForm`, `RegisterForm` và `EmailVerificationForm` xử lý tài khoản. `MainForm` sở hữu phiên, hiển thị danh sách bạn bè, Chat cá nhân, Chat nhóm và Chat chung (demo). Các panel quản lý timeline, trạng thái và gửi tệp. |
| `ChatApp.Server` | Console (`net10.0`). `Program` khởi tạo Firebase Admin và kiểm tra đọc/ghi Firestore. `ChatServer` nhận, định tuyến yêu cầu, quản lý phiên và gửi sự kiện. `Database` quản lý truy cập Firestore. |
| `ChatApp.Shared` | Thư viện (`net10.0`) chứa envelope, đóng khung TCP và DTO xác thực/nghiệp vụ. Cả Client và Server cùng tham chiếu thư viện. |

Các panel nhận sự kiện qua `MainForm`. `BeginInvoke` chuyển cập nhật control về luồng WinForms. Ứng dụng dùng balloon tip từ `NotifyIcon` và in đậm bạn bè hoặc nhóm có tin chưa đọc. Mốc đã đọc theo tài khoản/cuộc trò chuyện được lưu cục bộ dưới `LocalApplicationData/ChatApp/ReadState`. [MainForm](../ChatApp.Client/Forms/MainForm.cs) · [ReadStateStore](../ChatApp.Client/ReadStateStore.cs).

## Xác thực và vòng đời kết nối

1. Client gọi Firebase Auth REST qua HTTPS để đăng ký (`signUp`) hoặc đăng nhập (`signInWithPassword`). Firebase quản lý mật khẩu và liên kết xác minh email.
2. Client gửi ID token bằng `auth.firebase.request` tới `127.0.0.1:5000`. Firebase Admin xác minh token với `checkRevoked: true`. Server tra tài khoản theo UID đã xác minh, kiểm tra tài khoản còn hoạt động và email đã xác minh.
3. Server tra hồ sơ qua UID, hoặc tạo hồ sơ trong transaction khi đăng ký/hoàn tất hồ sơ. Sau đó server gắn `UserId` và hạn theo ID token lên socket. Một tài khoản chỉ có một kết nối đã xác thực tại một thời điểm.
4. Khi đã đăng nhập, WinForms gửi `system.ping.request` qua timer 15 giây và tránh gửi ping chồng nhau. Server chờ tối đa 60 giây để đọc một gói hoàn chỉnh. Ping giúp duy trì hoạt động của kết nối khi người dùng để rỗi. Hạn phiên vẫn lấy từ token.
5. Hết hạn được kiểm tra khi server xử lý gói. Đăng xuất, EOF, timeout đọc hoặc lỗi dẫn tới dọn socket/phiên. Khi phép tra cứu bạn bè thành công, server báo sự kiện online/offline cho bạn bè đang online. Client cũng tải lại trạng thái theo timer 5 giây. Sau khi mất phiên, đăng nhập lại để lấy token và tạo phiên mới. [FirebaseAuthClient](../ChatApp.Client/FirebaseAuthClient.cs) · [ChatServer](../ChatApp.Server/ChatServer.cs) · [FriendsPanel](../ChatApp.Client/Controls/FriendsPanel.cs).

## Giao thức và xử lý đồng thời

Mỗi frame có **4 byte độ dài JSON big-endian**, tiếp theo là **JSON UTF-8** tối đa 1 MiB. `PacketIO` đọc đủ số byte của header và body vì TCP truyền một luồng byte. Envelope gồm `Version` (hiện là 1), `Type`, `RequestId` và `Payload`. Yêu cầu `.request` có `RequestId` dạng GUID, phản hồi `.response` dùng lại ID và có payload `{Success, Data, Error}`. Event do server chủ động phát có `RequestId = null`. Timeout của yêu cầu phía client mặc định là 10 giây. Hết timeout để lại kết quả chưa xác định. Tải lại dữ liệu để kiểm tra trước khi thực hiện lại thao tác tạo.

Server dùng `AcceptTcpClientAsync`, rồi khởi chạy một `HandleClientAsync` cho từng kết nối. Handler đọc và xử lý tuần tự trên socket của mình, còn các handler khác có thể tiến hành đồng thời trong lúc chờ I/O. Đây là mô hình I/O bất đồng bộ, với một task xử lý mỗi kết nối và luồng giao diện WinForms riêng. Client dùng một vòng nhận cho mỗi socket, ghép phản hồi vào yêu cầu đang chờ bằng `RequestId` và chuyển event đến UI. `SemaphoreSlim` tuần tự hóa ghi frame theo stream. Server dùng khóa bảo vệ danh sách kết nối/phiên và chụp danh sách người nhận trước khi gửi I/O. [PacketIO](../ChatApp.Shared/PacketIO.cs) · [ProtocolClient](../ChatApp.Client/ProtocolClient.cs) · [ChatServer](../ChatApp.Server/ChatServer.cs).

Tin cá nhân và tin nhóm dùng chung bộ đếm ID `counters/messages`. Trên một tiến trình server, mỗi lần chỉ một giao dịch lưu tin được phép cập nhật bộ đếm. Phản hồi và phát sự kiện chạy sau khi đã nhả khóa ghi tin. Khi dừng, server đóng listener, gửi tín hiệu hủy, đóng các socket rồi đợi các handler xóa kết nối và phiên.

## Firestore và quyền nghiệp vụ

| Đường dẫn | Trường và cách dùng |
| --- | --- |
| `diagnostics/server-connection` | `CheckedAt`, `Application` dùng để kiểm tra đọc/ghi lúc khởi động. |
| `authUsers/{escapedUid}`, `usernames/{normalizedName}` | Mỗi document có `UserId` để ánh xạ UID đã xác minh và giữ username duy nhất. |
| `users/{id}` | `Id`, `FirebaseUid`, `Username`, `DisplayName`, `CreatedAt`. |
| `friendship/{minId}_{maxId}` | `UserInvite`, `UserReceive`, `Status` (`Pending` hoặc `Accepted`), `CreatedAt`. Người nhận mới có quyền trả lời lời mời. |
| `groups/{id}` | `Id`, `GroupName`, `CreatedBy`, `CreatedAt`, `MemberIds`. Tối đa 20 người kể cả chủ nhóm. |
| `messages/{id}` | `Id`, `ConversationKey`, `SenderId`, `ReceiverId`, `GroupId`, `Content`, `SendTime`. Khóa cuộc trò chuyện là `direct_{minId}_{maxId}` hoặc `group_{id}`. |
| `counters/{users,groups,messages}` | `LastId` tăng trong transaction cùng thao tác tạo hồ sơ, nhóm hoặc tin. |

`chat.send.request` lưu tin văn bản trước khi xác nhận với người gửi và phát `chat.message.event` tới những người nhận đang online. Gửi cá nhân yêu cầu quan hệ `Accepted`. Gửi và đọc lịch sử nhóm yêu cầu là thành viên. Chủ nhóm thêm bạn bè đã chấp nhận hoặc xóa thành viên, trừ chính mình. Lịch sử cá nhân tính khóa từ UserId của phiên và ID đối phương, vẫn có thể truy vấn dữ liệu cũ sau khi hủy kết bạn nếu hai hồ sơ còn tồn tại. Lịch sử dùng `BeforeId` để tải dần trang cũ, còn server hiện đọc các document cùng `ConversationKey` rồi lọc và sắp theo ID trong bộ nhớ. Chat chung (demo) dùng luồng broadcast riêng và không lưu lịch sử. [Database](../ChatApp.Server/Database.cs) · [ChatServer](../ChatApp.Server/ChatServer.cs).

Tệp chỉ gửi trong chat cá nhân giữa bạn bè đã chấp nhận khi người nhận online. Client gửi từng khối tối đa 64 KiB, giới hạn tệp 16 MiB. Server chuyển tiếp qua TCP. Client nhận ghép theo offset, đối chiếu SHA-256 và gửi biên nhận trước khi người dùng bấm **Lưu tệp**. Tệp chờ lưu ở bộ nhớ của client nhận trong phiên hiện tại. [Hợp đồng tệp](../ChatApp.Shared/Contracts/ChatExtras.cs) · [Chuyển tiếp](../ChatApp.Server/ChatServer.Extras.cs) · [Nhận và lưu tệp](../ChatApp.Client/Controls/DirectFileTransfer.cs).

## Giới hạn của bản bàn giao

- Kênh xác thực Firebase dùng HTTPS. Kênh chat dùng TCP `NetworkStream` dạng rõ trên loopback, gồm cả ID token trong gói xác thực. Firebase Admin xác minh danh tính, còn SHA-256 hỗ trợ kiểm tra tệp khi ghép. `messages.Content` lưu nội dung văn bản gốc. E2EE thuộc công việc #51 và chưa có trong mã nguồn đối chiếu. [Kết nối](../ChatApp.Client/ClientConnection.cs) · [Lưu tin](../ChatApp.Server/Database.cs).
- Phiên và presence nằm trong RAM của một server. Cấu hình hiện tại dành cho demo cùng máy. Dự án chưa có làm mới token tự động, chuyển tệp ngoại tuyến, đồng bộ mốc đọc qua nhiều thiết bị hoặc triển khai nhiều server. [ChatServer](../ChatApp.Server/ChatServer.cs) · [ReadStateStore](../ChatApp.Client/ReadStateStore.cs) · [DirectFileTransfer](../ChatApp.Client/Controls/DirectFileTransfer.cs).
