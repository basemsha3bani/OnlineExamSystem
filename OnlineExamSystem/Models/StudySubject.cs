using System.ComponentModel.DataAnnotations;

namespace OnlineExamSystem.Models;

public class StudySubject
{
    public int Id { get; set; }

    [Required, Display(Name = "Subject name")]
    public string SubjectName { get; set; }

    [Range(1, 50), Display(Name = "Number of chapters")]
    public int NumberOfChapters { get; set; } = 1;
}
