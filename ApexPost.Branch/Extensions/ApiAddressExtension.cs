using Microsoft.Maui.Controls.Xaml;
using ApexPost.Branch.Config;

namespace ApexPost.Branch.Extensions;

/// <summary>
/// Custom markup extension: {ext:ApiAddress} gives the API address this platform uses, and
/// {ext:ApiAddress Prefix='Server: '} adds a label in front. XAML calls ProvideValue once, when the page is built.
/// </summary>
[AcceptEmptyServiceProvider]
public sealed class ApiAddressExtension : IMarkupExtension<string>
{
    public string Prefix { get; set; } = string.Empty;

    public string ProvideValue(IServiceProvider serviceProvider) => Prefix + ApiConfig.BaseAddress;

    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) => ProvideValue(serviceProvider);
}
