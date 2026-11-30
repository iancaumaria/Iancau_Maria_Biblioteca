namespace Biblioteca.ViewModels;

public record AuthorBookItem(string Title, string Genre, decimal Price, int OrdersCount);

public class AuthorDetailsViewModel
{
    public int ID { get; set; }
    public string FullName { get; set; } = "";
    public List<AuthorBookItem> Books { get; set; } = [];
    public int TotalOrders { get; set; }
    public string? MostOrderedBook { get; set; } // [V4 = B0] cea mai comandată carte a autorului
}