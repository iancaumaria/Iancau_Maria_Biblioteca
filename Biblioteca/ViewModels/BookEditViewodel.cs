using System.ComponentModel.DataAnnotations;

namespace Biblioteca.ViewModels
{
    public class BookEditViewModel
    {
        public int ID { get; set; }
        public string? Description { get; set; }
        [Required, StringLength(200)] public string Title { get; set; } = string.Empty;
        public int Year { get; set; }
        [Range(0, 10000)] public decimal Price { get; set; }
        public int? AuthorID { get; set; }
        public int? GenreID { get; set; }
    }
}