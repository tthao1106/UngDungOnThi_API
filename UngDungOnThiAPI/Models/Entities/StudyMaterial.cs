using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class StudyMaterial
{
    public string MaterialId { get; set; } = null!;

    public string? AccountId { get; set; }

    public string? MaterialName { get; set; }

    public string? Description { get; set; }

    public string? FilePath { get; set; }

    public DateTime? UpdatedDate { get; set; }

    public string? SchoolId { get; set; }

    public string ScopeType { get; set; } = null!;

    public virtual Account? Account { get; set; }

    public virtual School? School { get; set; }
}
