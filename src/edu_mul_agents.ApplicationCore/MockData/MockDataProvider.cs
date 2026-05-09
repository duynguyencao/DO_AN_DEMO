using System.Text.Json;

namespace edu_mul_agents.ApplicationCore.MockData;

/// <summary>
/// Provider để đọc mock data từ JSON files.
/// Static class để đơn giản hóa việc sử dụng và dễ xóa sau khi có database thật.
/// </summary>
public static class MockDataProvider
{
    // Cache để tránh đọc file nhiều lần
    private static List<string>? _parentUserIds;
    private static Dictionary<string, List<string>>? _parentStudentMappings;

    /// <summary>
    /// Lấy danh sách Parent User IDs từ parents.json.
    /// Kết quả được cache trong memory.
    /// </summary>
    /// <returns>Danh sách userId của các Parent được phép truy cập</returns>
    public static List<string> GetParentUserIds()
    {
        if (_parentUserIds != null)
        {
            return _parentUserIds;
        }

        // Thử các đường dẫn có thể
        var possiblePaths = new List<string>();
        
        // 1. Từ BaseDirectory (bin/Debug/net8.0)
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        possiblePaths.Add(Path.Combine(baseDir, "MockData", "parents.json"));
        
        // 2. Tìm project root và đi vào source
        var projectRoot = FindProjectRoot(baseDir);
        if (projectRoot != null)
        {
            possiblePaths.Add(Path.Combine(projectRoot, "src", "edu_mul_agents.ApplicationCore", "MockData", "parents.json"));
        }

        // 3. Hardcoded path cho development
        possiblePaths.Add(@"D:\AProjects\edu-agents\src\edu_mul_agents.ApplicationCore\MockData\parents.json");

        string? foundPath = null;
        foreach (var path in possiblePaths)
        {
            if (File.Exists(path))
            {
                foundPath = path;
                break;
            }
        }

        if (foundPath == null)
        {
            _parentUserIds = new List<string>();
            return _parentUserIds;
        }

        var jsonContent = File.ReadAllText(foundPath);
        var data = JsonSerializer.Deserialize<ParentsData>(jsonContent, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        _parentUserIds = data?.ParentUserIds ?? new List<string>();
        return _parentUserIds;
    }

    /// <summary>
    /// Lấy danh sách Student IDs được mapping với một Parent.
    /// Đọc từ parent-student-mapping.json và cache kết quả.
    /// </summary>
    /// <param name="parentUserId">Azure AD user ID của Parent</param>
    /// <returns>List studentIds, rỗng nếu không có mapping</returns>
    public static List<string> GetStudentIdsForParent(string parentUserId)
    {
        // Load và cache mappings nếu chưa có
        if (_parentStudentMappings == null)
        {
            _parentStudentMappings = LoadParentStudentMappings();
        }

        return _parentStudentMappings.TryGetValue(parentUserId, out var studentIds) 
            ? studentIds 
            : new List<string>();
    }

    /// <summary>
    /// Đọc file parent-student-mapping.json và build dictionary.
    /// </summary>
    private static Dictionary<string, List<string>> LoadParentStudentMappings()
    {
        var result = new Dictionary<string, List<string>>();

        // Thử các đường dẫn có thể (same pattern as parents.json)
        var possiblePaths = new List<string>();
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        possiblePaths.Add(Path.Combine(baseDir, "MockData", "parent-student-mapping.json"));
        
        var projectRoot = FindProjectRoot(baseDir);
        if (projectRoot != null)
        {
            possiblePaths.Add(Path.Combine(projectRoot, "src", "edu_mul_agents.ApplicationCore", "MockData", "parent-student-mapping.json"));
        }
        possiblePaths.Add(@"D:\AProjects\edu-agents\src\edu_mul_agents.ApplicationCore\MockData\parent-student-mapping.json");

        string? foundPath = null;
        foreach (var path in possiblePaths)
        {
            if (File.Exists(path))
            {
                foundPath = path;
                break;
            }
        }

        if (foundPath == null)
        {
            return result;
        }

        var jsonContent = File.ReadAllText(foundPath);
        var data = JsonSerializer.Deserialize<ParentStudentMappingData>(jsonContent, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        // Build dictionary từ list mappings
        if (data?.Mappings != null)
        {
            foreach (var mapping in data.Mappings)
            {
                if (!string.IsNullOrEmpty(mapping.ParentUserId))
                {
                    result[mapping.ParentUserId] = mapping.StudentIds ?? new List<string>();
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Tìm thư mục gốc của project (chứa .sln hoặc .git)
    /// </summary>
    private static string? FindProjectRoot(string startDir)
    {
        var dir = new DirectoryInfo(startDir);
        while (dir != null)
        {
            if (dir.GetFiles("*.sln").Any() || dir.GetDirectories(".git").Any())
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        return null;
    }

    /// <summary>
    /// DTO class để deserialize parents.json
    /// </summary>
    private class ParentsData
    {
        public List<string> ParentUserIds { get; set; } = new();
    }

    /// <summary>
    /// DTO class để deserialize parent-student-mapping.json
    /// </summary>
    private class ParentStudentMappingData
    {
        public List<MappingEntry> Mappings { get; set; } = new();
    }

    private class MappingEntry
    {
        public string ParentUserId { get; set; } = string.Empty;
        public List<string> StudentIds { get; set; } = new();
    }
}


