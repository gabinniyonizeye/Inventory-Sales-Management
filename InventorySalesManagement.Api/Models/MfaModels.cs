using System.ComponentModel.DataAnnotations;

namespace InventorySalesManagement.Api.Models;

public class MfaVerifyRequest
{
    [Required, StringLength(2048)]
    public string ChallengeToken { get; set; } = "";

    [Required, StringLength(12, MinimumLength = 6)]
    public string Code { get; set; } = "";
}
