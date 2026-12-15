using System.Net.Sockets;
using ChatApp.Server;
using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

Console.WriteLine("Nhấn Ctrl+C để dừng server");
try
{
    string? projectId = Environment.GetEnvironmentVariable("FIREBASE_PROJECT_ID");
    if (projectId == null)
    {
        throw new InvalidOperationException("Chưa cấu hình FIREBASE_PROJECT_ID");
    }
    var database = new Database(projectId);
    await database.CheckConnectionAsync(cancellation.Token);
    Console.WriteLine("Đã đọc/ghi Firestore thành công");
    FirebaseApp.Create(new AppOptions
    {
        Credential = GoogleCredential.GetApplicationDefault(),
        ProjectId = projectId
    });
    ChatServer server = new ChatServer(database);
    await server.Run(5000, cancellation.Token);
}
catch (SocketException ex)
{
    Console.Error.WriteLine($"Lỗi mạng: {ex.Message}");
    Environment.ExitCode = 1;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Không thể khởi động server: {ex.Message}");
    Console.Error.WriteLine("Kiểm tra lại biến môi trường FIREBASE_PROJECT_ID, GOOGLE_APPLICATION_CREDENTIALS (đường dẫn hợp lệ) và kết nối mạng.");
    Environment.ExitCode = 1;
}
