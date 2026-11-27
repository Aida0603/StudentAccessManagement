namespace StudentAccessManagement.Web.ViewModels.Students;

public class StudentDetailsViewModel
{
    public StudentListItemViewModel Student { get; set; } = new();
    public bool IsAdmin { get; set; }
    public bool IsCurrentUser { get; set; }
}
