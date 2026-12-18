using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace Pbar6.Tests.World.Helpers;

public sealed class ExistingOrderDto
{
    [Column("ORDER_ID")]
    [JsonPropertyName("orderId")]
    public long Number { get; set; }

    public double Amount { get; set; }

    [Column("RISK")]
    [JsonPropertyName("riskLevel")]
    public string? Danger { get; set; }

    [NotMapped]
    [JsonIgnore]
    public bool IsBig => Amount > 500;
}
