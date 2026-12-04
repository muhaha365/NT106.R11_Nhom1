using System.Text.Json;

namespace ChatApp.Client;

// Lưu ID tin nhắn đã đọc gần nhất theo từng cuộc trò chuyện (1-1 và nhóm) cho mỗi tài khoản
// để khi đăng nhập lại vẫn nhận biết được tin nhắn mới gửi lúc offline và phát ping thông báo.
internal static class ReadStateStore
{
    private static readonly object Sync = new();
    private static readonly string StoreDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ChatApp",
        "ReadState");

    private static string DirectKey(int peerId) => $"direct_{peerId}";
    private static string GroupKey(int groupId) => $"group_{groupId}";

    private static string FilePath(int userId) => Path.Combine(StoreDirectory, $"user_{userId}.json");

    public static int GetDirectLastRead(int userId, int peerId) => GetLastRead(userId, DirectKey(peerId));
    public static int GetGroupLastRead(int userId, int groupId) => GetLastRead(userId, GroupKey(groupId));

    public static void MarkDirectRead(int userId, int peerId, int messageId) => MarkRead(userId, DirectKey(peerId), messageId);
    public static void MarkGroupRead(int userId, int groupId, int messageId) => MarkRead(userId, GroupKey(groupId), messageId);

    private static int GetLastRead(int userId, string key)
    {
        if (userId <= 0) return 0;
        lock (Sync)
        {
            var map = LoadNoLock(userId);
            return map.TryGetValue(key, out int id) ? id : 0;
        }
    }

    private static void MarkRead(int userId, string key, int messageId)
    {
        if (userId <= 0 || messageId <= 0) return;
        lock (Sync)
        {
            var map = LoadNoLock(userId);
            if (map.TryGetValue(key, out int current) && current >= messageId)
            {
                return;
            }
            map[key] = messageId;
            SaveNoLock(userId, map);
        }
    }

    private static Dictionary<string, int> LoadNoLock(int userId)
    {
        try
        {
            string path = FilePath(userId);
            if (!File.Exists(path)) return new Dictionary<string, int>();
            string json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<Dictionary<string, int>>(json) ?? new Dictionary<string, int>();
        }
        catch
        {
            return new Dictionary<string, int>();
        }
    }

    private static void SaveNoLock(int userId, Dictionary<string, int> map)
    {
        try
        {
            Directory.CreateDirectory(StoreDirectory);
            string json = JsonSerializer.Serialize(map);
            File.WriteAllText(FilePath(userId), json);
        }
        catch
        {
            // Không làm gián đoạn trải nghiệm chat nếu không ghi được file cấu hình cục bộ.
        }
    }
}
