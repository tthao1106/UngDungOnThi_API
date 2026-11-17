
using System.Text.RegularExpressions;

namespace UngDungOnThiAPI.Importer
{
    public class ParsedAnswer
    {
        public string AnswerLetter { get; set; } = "";
        public string AnswerContent { get; set; } = "";
        public bool IsCorrect { get; set; }
    }

    public class ParsedQuestion
    {
        public string QuestionID { get; set; } = "";
        public string QuestionContent { get; set; } = "";
        public string Explanation { get; set; } = "";
        public string ImageQuestion { get; set; } = "";
        public string ImageAnswer { get; set; } = "";
        public List<ParsedAnswer> Answers { get; set; } = new();
    }

    public class ExamQuestionParser
    {
        public static ParsedQuestion Parse(
            DatasetQuestion source,
            string filePath = "",
            int index = 0)
        {
            string prefix = Path.GetFileNameWithoutExtension(filePath);
            prefix = Regex.Replace(prefix, @"[^A-Za-z0-9_]", "_");

            string questionId = $"{prefix}_{index:D3}";

            bool isLiterature =
                !string.IsNullOrWhiteSpace(source.LiteratureQuestion);

            if (isLiterature)
            {
                if (string.IsNullOrWhiteSpace(source.LiteratureAnswer))
                    throw new Exception(
                        $"Câu Literature {questionId} chưa có đáp án.");

                return new ParsedQuestion
                {
                    QuestionID = questionId,
                    QuestionContent = source.LiteratureQuestion.Trim(),
                    Explanation = source.LiteratureSuggestion,
                    Answers = new List<ParsedAnswer>
                    {
                        new ParsedAnswer
                        {
                            AnswerLetter = "T",
                            AnswerContent = source.LiteratureAnswer.Trim(),
                            IsCorrect = true
                        }
                    }
                };
            }

            var parsed = new ParsedQuestion
            {
                QuestionID = questionId,
                Explanation = source.Explanation,
                ImageQuestion = source.ImageQuestion,
                ImageAnswer = source.ImageAnswer
            };

            string questionText = source.Question;
            var optionMarkers = Regex.Matches(
                questionText,
                @"(?m)(?:^|[\r\n\t]|[?!.])\s*\.?\s*([ABCD])\.\s*",
                RegexOptions.Singleline);

            if (optionMarkers.Count == 0)
            {
                throw new Exception(
                    $"Không tách được đáp án câu {source.ID}. " +
                    $"Nội dung gốc: {questionText}");
            }

            int firstOptionIndex = optionMarkers[0].Groups[1].Index;
            string questionContent = questionText[..firstOptionIndex];
            questionContent = Regex.Replace(
                questionContent,
                @"(?:\r?\n)\s*\.\s*$",
                "");
            parsed.QuestionContent = questionContent.Trim().TrimEnd('.');

            for (int optionIndex = 0; optionIndex < optionMarkers.Count; optionIndex++)
            {
                var marker = optionMarkers[optionIndex];
                string letter = marker.Groups[1].Value;
                int contentEnd = optionIndex + 1 < optionMarkers.Count
                    ? optionMarkers[optionIndex + 1].Index
                    : questionText.Length;
                string content = questionText[
                    (marker.Index + marker.Length)..contentEnd].Trim();

                if (optionIndex + 1 < optionMarkers.Count)
                {
                    string nextLetter =
                        optionMarkers[optionIndex + 1].Groups[1].Value;
                    int missingOptionCount =
                        nextLetter[0] - letter[0] - 1;
                    var contentLines = content.Split(
                        ['\r', '\n'],
                        StringSplitOptions.RemoveEmptyEntries
                            | StringSplitOptions.TrimEntries);

                    if (missingOptionCount == 1 && contentLines.Length == 2)
                    {
                        AddAnswer(letter, contentLines[0]);
                        AddAnswer(
                            ((char)(letter[0] + 1)).ToString(),
                            contentLines[1]);
                        continue;
                    }
                }

                AddAnswer(letter, content);
            }

            string[] expectedLetters = ["A", "B", "C", "D"];
            string[] optionLetters = parsed.Answers
                .Select(answer => answer.AnswerLetter)
                .ToArray();
            if (!optionLetters.SequenceEqual(expectedLetters))
            {
                throw new Exception(
                    $"Câu {source.ID} phải có đủ lựa chọn A-D. " +
                    $"Các đáp án parser tách được: [{string.Join(", ", optionLetters)}].");
            }

            string correctChoice = source.Choice.Trim();

            if (!parsed.Answers.Any(a =>
                a.AnswerLetter.Equals(
                    correctChoice,
                    StringComparison.OrdinalIgnoreCase)))
            {
                string parsedLetterList = string.Join(
                    ", ",
                    parsed.Answers.Select(a => a.AnswerLetter)
                );

                throw new Exception(
                    $"Đáp án đúng '{source.Choice}' không khớp câu {source.ID}. " +
                    $"Các đáp án parser tách được: [{parsedLetterList}]"
                );
            }

            return parsed;

            void AddAnswer(string letter, string content)
            {
                parsed.Answers.Add(new ParsedAnswer
                {
                    AnswerLetter = letter,
                    AnswerContent = content,
                    IsCorrect = letter.Equals(
                        source.Choice.Trim(),
                        StringComparison.OrdinalIgnoreCase)
                });
            }
        }
    }
}
