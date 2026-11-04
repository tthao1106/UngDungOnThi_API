using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class School
{
    public string SchoolId { get; set; } = null!;

    public string SchoolName { get; set; } = null!;

    public string Address { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string? PhoneNumber { get; set; }

    public int? Status { get; set; }

    public virtual ICollection<Account> Accounts { get; set; } = new List<Account>();

    public virtual ICollection<Exam> Exams { get; set; } = new List<Exam>();

    public virtual ICollection<Question> Questions { get; set; } = new List<Question>();

    public virtual ICollection<StudyMaterial> StudyMaterials { get; set; } = new List<StudyMaterial>();
}
