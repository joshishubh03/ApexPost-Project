using System.Reflection;
using ApexPost.Admin.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace ApexPost.Admin.Components.Shared;

/// <summary>
/// Puts the API's ValidationProblemDetails errors (400) next to the matching form inputs, so the admin sees
/// "weightKg: must be between 0.1 and 70" under the weight field. Errors for unknown fields go to the summary.
/// Place inside an EditForm.
/// </summary>
public sealed class ServerValidation : ComponentBase, IDisposable
{
    private ValidationMessageStore? store;
    private EditContext? editContext;
    private ApiProblem? applied;

    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    [Parameter]
    public ApiProblem? Problem { get; set; }

    protected override void OnParametersSet()
    {
        if (CurrentEditContext is null)
        {
            throw new InvalidOperationException($"{nameof(ServerValidation)} must be placed inside an EditForm.");
        }

        if (!ReferenceEquals(editContext, CurrentEditContext))
        {
            Detach();
            editContext = CurrentEditContext;
            store = new ValidationMessageStore(editContext);
            editContext.OnFieldChanged += OnFieldChanged;
        }

        if (ReferenceEquals(applied, Problem))
        {
            return;
        }

        applied = Problem;
        var context = editContext!;
        var messageStore = store!;
        messageStore.Clear();
        if (Problem is { StatusCode: 400 })
        {
            foreach (var (key, messages) in Problem.FieldErrors)
            {
                var property = FindProperty(context.Model, key);
                messageStore.Add(new FieldIdentifier(context.Model, property ?? string.Empty), messages);
            }
        }

        context.NotifyValidationStateChanged();
    }

    public void Dispose() => Detach();

    /// <summary>Maps "weightKg", "WeightKg" or "$.weightKg" to the model property name.</summary>
    public static string? FindProperty(object model, string key)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        var name = key.Split('.', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim('$', '[', ']') ?? key;
        return model.GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            ?.Name;
    }

    private void OnFieldChanged(object? sender, FieldChangedEventArgs e)
    {
        store?.Clear(e.FieldIdentifier);
        editContext?.NotifyValidationStateChanged();
    }

    private void Detach()
    {
        if (editContext is not null)
        {
            editContext.OnFieldChanged -= OnFieldChanged;
        }
    }
}
