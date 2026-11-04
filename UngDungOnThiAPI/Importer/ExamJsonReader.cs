
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UngDungOnThiAPI.Importer
{
    public class DatasetQuestion
    {
        [JsonPropertyName("ID")]
        public string ID { get; set; } = "";

        [JsonPropertyName("Image_Question")]
        public string ImageQuestion { get; set; } = "";

        [JsonPropertyName("Question")]
        public string Question { get; set; } = "";

        [JsonPropertyName("Choice")]
        public string Choice { get; set; } = "";

        [JsonPropertyName("Image_Answer")]
        public string ImageAnswer { get; set; } = "";

        [JsonPropertyName("Explanation")]
        public string Explanation { get; set; } = "";

        // Dữ liệu Literature
        [JsonPropertyName("Câu hỏi")]
        public string LiteratureQuestion { get; set; } = "";

        [JsonPropertyName("Gọi ý trả lời")]
        public string LiteratureSuggestion { get; set; } = "";

        [JsonPropertyName("Đáp án")]
        public string LiteratureAnswer { get; set; } = "";
    }

    public class ExamJsonReader
    {
        public async Task<List<DatasetQuestion>> ReadFileAsync(
            string filePath)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException(
                    $"Không tìm thấy file: {filePath}");

            await using FileStream stream = File.OpenRead(filePath);
            return await ReadAsync(stream);
        }

        public async Task<List<DatasetQuestion>> ReadAsync(Stream stream)
        {
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            var questions =
                await JsonSerializer.DeserializeAsync<List<DatasetQuestion>>(
                    stream, options);

            if (questions == null || questions.Count == 0)
                throw new Exception("Không đọc được dữ liệu JSON.");

            foreach (var q in questions)
            {
                bool isLiterature =
                    !string.IsNullOrWhiteSpace(q.LiteratureQuestion);

                if (isLiterature)
                {
                    if (string.IsNullOrWhiteSpace(q.LiteratureAnswer))
                        throw new Exception(
                            "Câu Literature không có Đáp án.");

                    continue;
                }

                if (string.IsNullOrWhiteSpace(q.ID))
                    throw new Exception("Phát hiện câu hỏi không có ID.");

                if (string.IsNullOrWhiteSpace(q.Question))
                    throw new Exception(
                        $"Câu hỏi {q.ID} không có nội dung.");

                if (string.IsNullOrWhiteSpace(q.Choice))
                    throw new Exception(
                        $"Câu hỏi {q.ID} không có đáp án.");
            }

            return questions;
        }
    }
}
