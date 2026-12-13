using System.ComponentModel.DataAnnotations;

namespace ApexPost.Web.Models;

public sealed class ReverseCounterTransactionInputModel
{
    // Nullable on purpose (Sonar S6964): [Required] never fails on a non-nullable Guid, so a form that leaves the id
    // out used to bind Guid.Empty and reach the service. Now the binder records a validation error instead.
    [Required]
    public Guid? TransactionId { get; set; }

    public bool IsRefund { get; set; }

    [Required, StringLength(250, MinimumLength = 3)]
    public string Reason { get; set; } = string.Empty;
}
