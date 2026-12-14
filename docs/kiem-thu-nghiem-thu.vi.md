# Biên bản kiểm thử ChatApp.Nhom1

_NT106 · Nhóm 1 · Đợt kiểm thử 14–15/12/2026_

## Gửi nhận và lịch sử (#37–38)

Bài chạy dùng `ProtocolClient`, `ChatServer` và TCP loopback. Server đọc/ghi bằng `Database` với Firestore Emulator và tài khoản mẫu có phiên thử nghiệm. Phần đăng nhập qua Firebase Authentication được để riêng cho buổi demo.

| Ca kiểm thử | Kết quả quan sát |
| --- | --- |
| Hai client gửi nhận trực tiếp | Nhận **25/25 tin**, không thiếu hoặc trùng. Nội dung tiếng Việt và emoji đến nguyên vẹn. Nội dung và ID trong response khớp event phía nhận. p95 **12,08 ms** từ lúc gửi request đến lúc có cả response và event. |
| Lịch sử cá nhân, giới hạn 10 tin/trang | Ba trang **10 / 10 / 5** khớp toàn bộ 25 ID đã gửi. Sau đăng xuất và kết nối lại, vẫn đọc được đúng lịch sử. |
| Lịch sử nhóm, giới hạn 10 tin/trang | Ba trang **10 / 10 / 10** khớp toàn bộ 30 ID đã gửi. Tin mỗi trang theo thứ tự tăng dần; `BeforeId` loại ID mốc và lượt cuối dừng đúng. |
| Cuộn lên trong WinForms | Cả chat cá nhân và chat nhóm chỉ gửi một request cho trang cũ. Trang mới được chèn ở đầu và dòng đang đọc giữ nguyên vị trí trên màn hình. |

Server hiện đọc các document cùng `ConversationKey` trước khi lọc và lấy trang trong bộ nhớ. Kết quả xác nhận giao diện phân trang và tính đúng của dữ liệu trả về, với tập dữ liệu nêu trên.

## Tải và vòng đời kết nối (#39, #41)

Mỗi bài tải giữ đủ số socket và chạy 12 lượt ping đồng thời. CPU là thời gian xử lý của tiến trình server trong khoảng đo. RAM là working set cao nhất lấy mẫu sau mỗi lượt. Số liệu đo cục bộ trên Windows.

| Socket | Ping nhận được | p95 ping | CPU / thời gian đo | RAM cao nhất lấy mẫu | Socket còn lại khi server dừng |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 50 | 600/600 | 83,33 ms | 922 / 1.628 ms | 47,2 MiB | 0 |
| 100 | 1.200/1.200 | 61,48 ms | 1.406 / 1.570 ms | 49,3 MiB | 0 |

Trong ca tải hỗn hợp, **5 client chat** gửi đồng thời và **95 client** tạo tải ping trên cùng một server. Server lưu đủ **30/30 tin**, phát đúng **120/120 event** đến bốn thành viên còn lại của từng tin và trả đủ **380/380 response ping**. Sau đăng xuất, phiên của tài khoản được dọn, tài khoản kết nối lại và tải được lịch sử. Khi dừng server, cả danh sách socket và phiên đều về 0.

| Lỗi quan sát trước khi sửa | Thay đổi đã kiểm thử |
| --- | --- |
| Năm client ghi tin đồng thời khiến Firestore Emulator báo `Transaction lock timeout` trên bộ đếm ID dùng chung. | Mỗi tiến trình server cho một giao dịch lưu tin chạy tại một thời điểm. Gửi response và event ở ngoài phần chờ bộ đếm. |
| Ở lần kiểm tra 50 kết nối, `Run` trả về khi vẫn còn một socket trong danh sách. | Dừng nhận kết nối, hủy và đóng các socket, rồi đợi handler dọn kết nối và phiên trước khi `Run` trả về. |

Build toàn bộ solution thành công, có 0 lỗi và 0 cảnh báo. Các bài tải dùng kết nối ngắn trên localhost. RAM trên bảng phản ánh khoảng đo này.

## Giao diện FHD và 2K (#40)

Chạy cửa sổ WinForms thật trên Windows với tỉ lệ 150%, ở kích thước ngoài **1920×1080** và **2560×1440**, nối với server cục bộ trả dữ liệu mẫu theo protocol. Vùng lịch sử, khung nhập, nút gửi và tin nhắn tiếng Việt nhiều dòng đều hiển thị ở cả hai kích thước. **Shift+Enter** xuống dòng, **Enter** gửi đúng nội dung nhiều dòng và xóa bản nháp.

Ở cửa sổ nhỏ nhất đo được **1278×816**, khu chat và các thao tác vẫn dùng được. Danh sách nhóm rút gọn nhãn dài và có thanh cuộn ngang.

## Báo cáo, demo và tổng duyệt (#42–45)

- Báo cáo mô tả kiến trúc, luồng TCP/JSON, lưu trữ và trách nhiệm từng module. [Báo cáo kiến trúc](bao-cao-kien-truc.vi.md).
- Slide bảo vệ có sơ đồ kiến trúc, luồng gửi tin nhóm, ảnh WinForms và ghi chú cho từng người. [Slide PowerPoint](NT106_Nhom1_BaoVe_ChatApp.pptx).
- Kịch bản có trình tự demo 8 phút, phân vai, câu hỏi phản biện và điều kiện bổ sung E2EE khi task #51 tích hợp xong. [Kịch bản demo và phản biện](demo-va-phan-bien.vi.md).
- Bài chạy thử demo cục bộ xác nhận gửi nhận nhóm, tín hiệu đang nhập/đã xem, nhận tệp nhiều khối và kiểm tra SHA-256. Kết nối có ping giữ được phiên qua mốc 60 giây, còn client không gửi tín hiệu bị dọn phiên và phát trạng thái offline.
- Buổi tổng duyệt có đủ thành viên và luồng đầy đủ với Firebase project của nhóm vẫn chờ tài khoản thử đã xác minh và cấu hình demo.
