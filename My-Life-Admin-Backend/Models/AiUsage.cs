namespace My_Life_Admin.Models;

public class AiUsage
{
    public const int WholeApp = 0;

    public DateOnly Day { get; set; }

    // WholeApp for the row that counts the requests of all users together.
    public int UserId { get; set; }

    public int Requests { get; set; }
}
