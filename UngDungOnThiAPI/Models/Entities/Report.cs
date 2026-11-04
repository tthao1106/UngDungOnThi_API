using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class Report
{
    public string ReportId { get; set; } = null!;

    public string? AccountId { get; set; }

    public string? ReportType { get; set; }

    public string? Content { get; set; }

    public DateTime? CreatedDate { get; set; }

    public virtual Account? Account { get; set; }
}
