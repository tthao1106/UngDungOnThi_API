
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

            string questionText = source.Question.Replace("\t", " ");

            var matches = Regex.Matches(
                 questionText,
                 @"(?m)(?:^|\n)\s*([ABCD])\.\s*(.*?)(?=(?:\n\s*[ABCD]\.\s*)|\s*$)",
                 RegexOptions.Singleline);

            if (matches.Count > 0)
            {
                int firstOptionIndex = matches[0].Index;
                parsed.QuestionContent =
                    questionText.Substring(0, firstOptionIndex).Trim();

                foreach (Match match in matches)
                {
                    string letter = match.Groups[1].Value.Trim();

                    parsed.Answers.Add(new ParsedAnswer
                    {
                        AnswerLetter = letter,
                        AnswerContent = match.Groups[2].Value.Trim(),
                        IsCorrect = letter.Equals(
                            source.Choice.Trim(),
                            StringComparison.OrdinalIgnoreCase)
                    });
                }
            }
            else
            {
                parsed.QuestionContent = questionText.Trim();
            }

            if (parsed.Answers.Count == 0)
            {
                throw new Exception(
                    $"Không tách được đáp án câu {source.ID}. " +
                    $"Nội dung gốc: {questionText}"
                );
            }

            string correctChoice = source.Choice.Trim();

            if (!parsed.Answers.Any(a =>
                a.AnswerLetter.Equals(
                    correctChoice,
                    StringComparison.OrdinalIgnoreCase)))
            {
                string parsedLetters = string.Join(
                    ", ",
                    parsed.Answers.Select(a => a.AnswerLetter)
                );

                throw new Exception(
                    $"Đáp án đúng '{source.Choice}' không khớp câu {source.ID}. " +
                    $"Các đáp án parser tách được: [{parsedLetters}]"
                );
            }

            return parsed;

        }
    }
}
