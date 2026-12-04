using System.ComponentModel.DataAnnotations;

namespace InventorySalesManagement.Api.Models;

// This describes the information sent by the login form.
public class LoginRequest
{
    [Required, StringLength(100)]
    public string UserName { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";
}
