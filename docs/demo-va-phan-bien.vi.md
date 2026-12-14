# Kịch bản demo và phản biện ChatApp.Nhom1

_Môn NT106 · Nhóm 1 · Thời lượng đề xuất 8 phút demo và 3 phút hỏi đáp._

## Phân vai

| Người | Phần trình bày | Thao tác |
| --- | --- | --- |
| Long | Slide 1–3, kiến trúc và xác thực | Bật server, giới thiệu ba tầng, thao tác tài khoản B và theo dõi console. |
| Bảo Chương | Slide 4–6, giao thức và lưu lịch sử | Thao tác tài khoản A, gửi tin, mở lại lịch sử và giải thích frame/`RequestId`. Trả lời trạng thái E2EE. |
| Lê Anh | Slide 7–9, demo và kiểm thử | Điều phối thời gian, thao tác tài khoản C nếu dùng, đối chiếu SHA-256 và ghi kết quả diễn tập. |

## Chuẩn bị trước giờ demo

- Dùng **một máy Windows** có .NET 10 SDK và Internet truy cập được Firebase. Client xác thực và server đều mặc định `127.0.0.1:5000`. Chạy một server và hai hoặc ba tiến trình client WinForms riêng. Đặt hai cửa sổ A/B cạnh nhau, giữ console server ở phía sau.
- Dùng Firebase project thử nghiệm của nhóm, đã bật Email/Password và Cloud Firestore. Chuẩn bị tài khoản Firebase thật dành cho thử nghiệm, có email đã xác minh và hồ sơ ứng dụng đã tạo. A/B là hai tài khoản riêng. C là tài khoản thứ ba để thử quyền nhóm. Nếu thiếu C, vẫn demo nhóm với A/B. Thử đăng nhập trước và đăng xuất mọi phiên cũ.
- Chuẩn bị A/B đã kết bạn và một cuộc trò chuyện thử có nhiều tin ngắn để cuộn lên tải lịch sử. Nếu có C, để A/C chưa kết bạn khi bắt đầu để minh họa **Tìm người → Kết bạn → Lời mời → Chấp nhận**. Chuẩn bị tệp vô hại khoảng 130 KiB để đi qua nhiều khối và chọn thư mục tạm để lưu bản nhận.
- Cấp biến môi trường trong các terminal dùng để khởi chạy. Server dùng `FIREBASE_PROJECT_ID` và Application Default Credentials. Có thể đặt `GOOGLE_APPLICATION_CREDENTIALS` trỏ tới JSON service account lưu ngoài repo. Mỗi terminal client dùng `FIREBASE_WEB_API_KEY` của cùng Firebase project. Dùng giá trị cấu hình đã có của nhóm và che nhập liệu, token, đường dẫn chứa thông tin cá nhân khi chia sẻ màn hình.
- Chạy từ thư mục solution. Khởi chạy server trước ở terminal riêng, đợi báo đọc/ghi Firestore thành công và đang chờ tại cổng 5000. Tiếp theo chạy lệnh client tại từng terminal có cấu hình.

```powershell
dotnet build .\ChatApp.Nhom1.slnx
```

Terminal server, thay các giá trị mẫu bằng cấu hình thử nghiệm của nhóm.

```powershell
$env:FIREBASE_PROJECT_ID = '<project-id-demo>'
$env:GOOGLE_APPLICATION_CREDENTIALS = '<duong-dan-ngoai-repo-den-service-account.json>'
dotnet run --no-build --no-launch-profile --project .\ChatApp.Server\ChatApp.Server.csproj
```

Mỗi terminal client, dùng cùng Web API key.

```powershell
$env:FIREBASE_WEB_API_KEY = '<web-api-key-demo>'
dotnet run --no-build --no-launch-profile --project .\ChatApp.Client\ChatApp.Client.csproj
```

## Trình tự demo và bằng chứng cần thấy

| Thời gian | Thao tác | Kết quả quan sát trực tiếp |
| --- | --- | --- |
| 00:00–01:00 | Long mở console, chỉ điểm server sẵn sàng và đăng nhập B. Bảo Chương đăng nhập A. Nếu có C, mở C ở cửa sổ thứ ba. | A/B hiển thị hai danh tính khác nhau. Danh sách bạn bè và nhóm tải được. Long giới thiệu đường HTTPS tới Firebase Auth và TCP loopback tới server. |
| 01:00–02:15 | A chọn B trong **Bạn bè**. A nhập một lúc và gửi `NT106-A-to-B`. B mở đúng cuộc trò chuyện và trả lời. | B thấy nội dung do A gửi và A nhận tin trả lời. Với cả hai cùng mở đúng chat và B đang online, chỉ báo đang nhập/đã xem có thể quan sát ở phía đối diện. |
| 02:15–03:30 | B bấm **Đăng xuất**. A quan sát cột trạng thái rồi gửi `NT106-khi-B-offline`. B đăng nhập lại và chọn A. Cuộn lên trong cuộc trò chuyện đã chuẩn bị nhiều tin. | B đổi offline rồi online trên A. B tải được tin gửi lúc offline từ lịch sử, và thấy tin cũ hơn khi cuộn. Nếu presence chưa đổi, đợi một lượt làm mới hoặc bấm **Tải lại**. |
| 03:30–04:50 | Lê Anh đưa A vào **Chat nhóm → Tạo nhóm**, chọn B và gửi `NT106-group`. Nếu có C, nhóm mới ban đầu chỉ có A/B. Kết bạn A/C, rồi để A thêm C từ phần quản lý thành viên và mở nhóm trên C. | B nhận tin nhóm. C thấy nhóm sau khi được thêm, và có thể đọc lịch sử nhóm khi đã là thành viên. Ở B, thao tác quản lý thành viên dành cho chủ nhóm bị giới hạn. |
| 04:50–06:10 | Trở lại **Chat cá nhân**. A chọn B, bấm **Gửi tệp** và chọn tệp mẫu. B bấm **Lưu tệp** rồi lưu thành tên khác. | A báo B đã nhận và kiểm tra tệp. B tìm được tệp đã lưu. Bên trình bày chiếu hai giá trị SHA-256 trùng nhau bằng `Get-FileHash`. |
| 06:10–07:20 | Để A/B mở, không thao tác hơn 60 giây và dùng khoảng chờ để trình bày frame, ID token và ping. Sau đó gửi `NT106-sau-khi-roi` và kiểm tra B nhận. | Cửa sổ vẫn giữ phiên sau khoảng để rỗi và tin mới tới B. Console bản này không in đáp ứng từng ping. Bằng chứng trực quan là phiên còn dùng được sau 60 giây. |
| 07:20–08:00 | Long đăng xuất B, Lê Anh chốt kết quả. Nếu còn thời gian, A thử gửi tệp mẫu cho B khi B đang offline. | B quay về form đăng nhập. Nếu thử gửi tệp offline, A thấy lỗi người nhận offline. |

So sánh tệp gốc và bản nhận trong PowerShell, thay bằng đường dẫn thực tế.

```powershell
$originalHash = (Get-FileHash -LiteralPath '.\mau-goc.bin' -Algorithm SHA256).Hash
$receivedHash = (Get-FileHash -LiteralPath '.\mau-da-nhan.bin' -Algorithm SHA256).Hash
$originalHash
$receivedHash
$originalHash -eq $receivedHash
```

## Tổng duyệt và tình huống gián đoạn

- Chạy hết một lượt đúng thứ tự trên, bấm giờ và ghi commit, kết quả theo bước, lỗi thực tế và người phụ trách sửa. Kiểm tra A/B mở đúng peer trước các bước typing/seen và cho B lưu hết tệp đang chờ từ buổi trước. Chụp hoặc quay một lượt đã xác nhận với tài khoản thử nghiệm để dự phòng. Ghi kết quả tổng duyệt cùng bằng chứng trong biên bản. [Biên bản kiểm thử nghiệm thu](kiem-thu-nghiem-thu.vi.md).
- Khi lỗi kết nối/Firebase, đọc thông báo và console. Kiểm tra server đã listen, các biến cùng project, Internet, và email đã xác minh. Nếu client mất phiên, quay về đăng nhập. Nếu gửi tin hết thời gian chờ, mở lại lịch sử kiểm tra trước khi gửi lại vì Firestore có thể đã ghi tin.
- Dành tối đa 30 giây khôi phục trong buổi trình bày. Nếu vẫn lỗi, nói rõ bước nào chưa quan sát được rồi chiếu đúng ảnh/video dự phòng đã quay. Nếu chưa có bản ghi, trình bày sơ đồ, console và kết quả đã quan sát, đồng thời ghi bước còn thiếu vào biên bản.

## Câu hỏi phản biện

| Câu hỏi | Câu trả lời ngắn |
| --- | --- |
| TCP có đáng tin cậy rồi, tại sao phải có header? | TCP đảm bảo thứ tự byte. Một lần đọc có thể chỉ nhận một phần frame hoặc kéo qua ranh giới frame. Header 4 byte big-endian cho biết số byte JSON cần đọc tiếp. Giới hạn 1 MiB kiểm soát kích thước từng frame. |
| `RequestId` có tác dụng gì khi còn có `Type`? | Nhiều yêu cầu cùng loại có thể chờ trên một socket. GUID xác định đúng yêu cầu sở hữu phản hồi. Event chủ động để ID null. |
| Server có một thread riêng cho từng user không? | Mỗi socket có một task xử lý với I/O bất đồng bộ. Handler của socket xử lý tuần tự và nhường khi chờ I/O. Khóa trạng thái bảo vệ danh sách phiên. Khóa ghi theo stream giữ nguyên ranh giới frame. |
| Heartbeat có làm mới Firebase token không? | Timer gửi ping mỗi 15 giây khi có phiên. Server đặt timeout 60 giây để đọc gói và kiểm tra hạn phiên từ token. Người dùng đăng nhập lại khi phiên hết hạn. |
| Server lấy danh tính và kiểm tra quyền ở đâu? | UID đến từ token đã xác minh, rồi được ánh xạ sang `UserId` của socket. Server dùng `UserId` này để kiểm tra bạn bè đã chấp nhận khi gửi riêng, tư cách thành viên khi gửi/đọc nhóm và chủ nhóm khi chỉnh thành viên. |
| Bấm gửi thành công có nghĩa đối phương đã xem? | Với tin văn bản, phản hồi xác nhận server đã lưu. Người nhận online có thể nhận event, người nhận offline lấy lại qua lịch sử. Chỉ báo đã xem ở chat cá nhân là tín hiệu riêng. |
| Tin tới người offline thì file có như vậy không? | Firestore lưu tin văn bản để tải lịch sử. Tệp chuyển qua server tới bạn đang online, ghép từng khối tối đa 64 KiB và đối chiếu SHA-256. Biên nhận cho biết client nhận đã kiểm tra được tệp. Bấm **Lưu tệp** để ghi ra đĩa. |
| Firebase đã dùng HTTPS, đoạn chat có được mã hóa không? | HTTPS bảo vệ đường client–Firebase Auth. Socket ứng dụng hiện là TCP loopback dùng `NetworkStream`. Server đọc được ID token, tin và dữ liệu tệp. SHA-256 cho tệp kiểm tra lỗi nội dung khi ghép. |
| Lịch sử đã phân trang thì chi phí đọc có giảm theo kích thước trang không? | Client dùng `BeforeId`, nhưng server vẫn đọc các document cùng `ConversationKey` rồi lọc và sắp trong bộ nhớ. Chi phí đọc tăng theo độ dài hội thoại. |
| Gỡ bạn hoặc bị xóa khỏi nhóm có ảnh hưởng lịch sử không? | Lịch sử nhóm kiểm tra `MemberIds` hiện tại. Lịch sử cá nhân xác định theo cặp `UserId` và có thể đọc tin đã lưu nếu còn hồ sơ hai bên. Gửi tin mới yêu cầu vẫn là bạn bè. |

## Điều kiện bổ sung demo E2EE

Công việc #51 của Bảo Chương đang làm. Bản `68d2aab` lưu `messages.Content` dạng văn bản và chưa có E2EE. Chỉ thêm một mục demo E2EE sau khi nhánh đã tích hợp, xác nhận commit và phạm vi tính năng thực sự được bảo vệ.

1. Dùng hai tài khoản thử nghiệm gửi một chuỗi dễ nhận diện trong loại hội thoại được hỗ trợ. Kiểm tra chính người nhận giải mã và hiển thị đúng.
2. Đối chiếu payload và bản ghi Firestore bằng dữ liệu thử để xác nhận server/lớp lưu trữ nhận ciphertext ở trường nội dung trong phạm vi hỗ trợ và không có khóa giải mã của client.
3. Thử từ chối ở client đối với bản tin thử đã đổi ciphertext/tag hoặc không có khóa phù hợp. Kiểm tra đọc lại lịch sử sau khi đăng nhập lại nếu phạm vi tích hợp bao gồm lịch sử. Ghi lại phần nào vẫn chỉ là thiết kế.
