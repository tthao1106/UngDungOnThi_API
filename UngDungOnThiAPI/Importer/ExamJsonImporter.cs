
using Microsoft.Data.Sqlite;
using System.Text.RegularExpressions;
using UngDungOnThiAPI.Importer;

namespace UngDungOnThiAPI.Importer
{
    public class ExamJsonImporter
    {
        private readonly ExamJsonReader _reader;
        private readonly string _connectionString;

        public ExamJsonImporter(string dbPath)
        {
            _reader = new ExamJsonReader();

            _connectionString =
                $"Data Source={dbPath};Foreign Keys=True";
        }

        public async Task ImportAsync(
            string filePath,
            string subjectId)
        {
            // 1. Đọc JSON
            var sourceQuestions =
                await _reader.ReadFileAsync(filePath);

            if (sourceQuestions.Count == 0)
                throw new Exception("File JSON không có câu hỏi.");

            // 2. Tách dữ liệu câu hỏi
            var parsedQuestions = sourceQuestions
                .Select((q, index) =>
                    ExamQuestionParser.Parse(q, filePath, index + 1))
                .ToList(); foreach (var q in parsedQuestions)
            {
                if (q.Answers.Count == 0)
                {
                    throw new Exception(
                        $"Câu {q.QuestionID} chưa có đáp án.");
                }
            }


            // 3. Tạo ID đề
            string examName =
                Path.GetFileNameWithoutExtension(filePath);

            string examId = $"EXAM_{subjectId}_{examName}";

            using var connection =
                new SqliteConnection(_connectionString);

            await connection.OpenAsync();

            using var transaction =
                connection.BeginTransaction();

            try
            {
                // 4. Kiểm tra đề đã tồn tại chưa
                using (var checkCommand = connection.CreateCommand())
                {
                    checkCommand.Transaction = transaction;
                    checkCommand.CommandText = @"
                        SELECT COUNT(*)
                        FROM EXAM
                        WHERE ExamID = $examId;
                    ";

                    checkCommand.Parameters.AddWithValue(
                        "$examId", examId);

                    long exists = (long)await checkCommand.ExecuteScalarAsync()!;

                    if (exists > 0)
                    {
                        throw new Exception(
                            $"Đề {examName} đã tồn tại trong database.");
                    }
                }

                string? topicId;
                using (var topicCommand = connection.CreateCommand())
                {
                    topicCommand.Transaction = transaction;
                    topicCommand.CommandText = @"
                        SELECT TopicID
                        FROM TOPIC
                        WHERE SubjectID = $subjectId
                        ORDER BY
                            CASE WHEN TopicName = 'Tổng hợp đề thi' THEN 0 ELSE 1 END,
                            TopicID
                        LIMIT 1;
                    ";
                    topicCommand.Parameters.AddWithValue("$subjectId", subjectId);
                    topicId = (string?)await topicCommand.ExecuteScalarAsync();
                }

                if (topicId is null)
                {
                    throw new InvalidOperationException(
                        $"Không tìm thấy chuyên đề để gán câu hỏi cho môn {subjectId}.");
                }

                // 5. Thêm đề thi
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = @"
                        INSERT INTO EXAM
                        (
                            ExamID,
                            ExamName,
                            Description,
                            Duration,
                            TotalQuestions,
                            ScopeType,
                            AccountID,
                            ExamType,
                            CreatedDate,
                            Status,
                            SubjectID
                        )
                        VALUES
                        (
                            $examId,
                            $examName,
                            $description,
                            50,
                            $totalQuestions,
                            'SYSTEM',
                            'AC001',
                            'DATASET',
                            CURRENT_TIMESTAMP,
                            1,
                            $subjectId
                        );
                    ";

                    command.Parameters.AddWithValue(
                        "$examId", examId);

                    command.Parameters.AddWithValue(
                        "$examName", examName);

                    command.Parameters.AddWithValue(
                        "$description", $"Đề thi từ dataset {examName}");

                    command.Parameters.AddWithValue(
                        "$totalQuestions", parsedQuestions.Count);

                    command.Parameters.AddWithValue(
                        "$subjectId", subjectId);

                    await command.ExecuteNonQueryAsync();
                }

                // 6. Thêm từng câu hỏi và đáp án
                int questionOrder = 1;

                foreach (var question in parsedQuestions)
                {
                    // Thêm QUESTION
                    using (var command = connection.CreateCommand())
                    {
                        command.Transaction = transaction;
                        command.CommandText = @"
                            INSERT INTO QUESTION
                            (
                                QuestionID,
                                QuestionContent,
                                QuestionType,
                                Difficulty,
                                ScopeType,
                                SchoolID,
                                Explanation,
                                TopicID,
                                ImageSource,
                                ImageAnswer,
                                AccountID
                            )
                            VALUES
                            (
                                $id,
                                $content,
                                'MULTIPLE_CHOICE',
                                NULL,
                                'SYSTEM',
                                NULL,
                                $explanation,
                                $topicId,
                                $imageQuestion,
                                $imageAnswer,
                                'AC001'
                            );
                        ";

                        command.Parameters.AddWithValue(
                            "$id", question.QuestionID);

                        command.Parameters.AddWithValue(
                            "$content", question.QuestionContent);
                        command.Parameters.AddWithValue("$topicId", topicId);

                        command.Parameters.AddWithValue(
                            "$explanation",
                            (object?)question.Explanation ?? DBNull.Value);

                        command.Parameters.AddWithValue(
                            "$imageQuestion",
                            string.IsNullOrWhiteSpace(question.ImageQuestion)
                                ? DBNull.Value
                                : question.ImageQuestion);

                        command.Parameters.AddWithValue(
                            "$imageAnswer",
                            string.IsNullOrWhiteSpace(question.ImageAnswer)
                                ? DBNull.Value
                                : question.ImageAnswer);

                        await command.ExecuteNonQueryAsync();
                    }

                    // Thêm ANSWER
                    foreach (var answer in question.Answers)
                    {
                        string answerId =
                            $"{question.QuestionID}_{answer.AnswerLetter}";

                        using var command = connection.CreateCommand();
                        command.Transaction = transaction;

                        command.CommandText = @"
                            INSERT INTO ANSWER
                            (
                                AnswerID,
                                AnswerContent,
                                AnswerLetter,
                                IsCorrect,
                                QuestionID
                            )
                            VALUES
                            (
                                $answerId,
                                $content,
                                $letter,
                                $isCorrect,
                                $questionId
                            );
                        ";

                        command.Parameters.AddWithValue(
                            "$answerId", answerId);

                        command.Parameters.AddWithValue(
                            "$content", answer.AnswerContent);

                        command.Parameters.AddWithValue(
                            "$letter", answer.AnswerLetter);

                        command.Parameters.AddWithValue(
                            "$isCorrect", answer.IsCorrect ? 1 : 0);

                        command.Parameters.AddWithValue(
                            "$questionId", question.QuestionID);

                        await command.ExecuteNonQueryAsync();
                    }

                    // Thêm EXAM_QUESTION
                    using (var command = connection.CreateCommand())
                    {
                        command.Transaction = transaction;

                        command.CommandText = @"
                            INSERT INTO EXAM_QUESTION
                            (
                                ExamID,
                                QuestionID,
                                QuestionOrder
                            )
                            VALUES
                            (
                                $examId,
                                $questionId,
                                $questionOrder
                            );
                        ";

                        command.Parameters.AddWithValue(
                            "$examId", examId);

                        command.Parameters.AddWithValue(
                            "$questionId", question.QuestionID);

                        command.Parameters.AddWithValue(
                            "$questionOrder", questionOrder);

                        await command.ExecuteNonQueryAsync();
                    }

                    questionOrder++;
                }

                // 7. Hoàn tất transaction
                transaction.Commit();

                Console.WriteLine(
                    $"Import thành công: {examName} - " +
                    $"{parsedQuestions.Count} câu hỏi.");
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }
    }
}
