
namespace UngDungOnThiAPI.DTOs
{
    public class CreateExamRequest
    {
        public string ExamName { get; set; } = null!;
        public string? Description { get; set; }
        public int Duration { get; set; }
        public string ExamType { get; set; } = null!;
        public string SubjectId { get; set; } = null!;

        public List<CreateExamQuestionRequest> Questions { get; set; } = new();
    }

    public class CreateExamQuestionRequest
    {
        public string QuestionId { get; set; } = null!;
        public int QuestionOrder { get; set; }
        public int? PartNumber { get; set; }
    }
}
