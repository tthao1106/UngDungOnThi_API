
namespace UngDungOnThiAPI.Importer
{
    public class DatasetFolderImporter
    {
        private readonly ExamJsonImporter _importer;

        // Ánh xạ tên thư mục với SubjectID trong SQLite
        private readonly Dictionary<string, string> Subject =
            new(StringComparer.OrdinalIgnoreCase)
            {
                { "Math", "SUB_MATH" },
                { "Mathematics", "SUB_MATH" },
                { "Literature", "SUB_LIT" },
                { "English", "SUB_ENG" }
            };

        public DatasetFolderImporter(ExamJsonImporter importer)
        {
            _importer = importer;
        }

        public async Task ImportAllAsync(string datasetPath)
        {
            if (!Directory.Exists(datasetPath))
                throw new DirectoryNotFoundException(datasetPath);

            foreach (var folder in Directory.GetDirectories(datasetPath))
            {
                string folderName = Path.GetFileName(folder);

                if (!Subject.TryGetValue(
                    folderName, out string? subjectId))
                {
                    Console.WriteLine(
                        $"Bỏ qua thư mục chưa ánh xạ: {folderName}");
                    continue;
                }

                var files = Directory.GetFiles(
                    folder, "*.json", SearchOption.AllDirectories);

                Console.WriteLine(
                    $"\nMôn {folderName}: {files.Length} file.");

                foreach (var file in files)
                {
                    try
                    {
                        await _importer.ImportAsync(file, subjectId);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine(
                            $"Lỗi file {Path.GetFileName(file)}: {ex.Message}");
                    }
                }
            }
        }
    }
}
