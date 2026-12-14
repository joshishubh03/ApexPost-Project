using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApexPost.Web.Controllers;

/// <summary>
/// WEEK 6 A2 DEMO (branch week6-vuln-demo only, never merged). DELIBERATELY VULNERABLE: reflected XSS.
/// GET /VulnDemo/Echo?text=... shows the text back; the view writes it without HTML encoding.
/// </summary>
[Authorize]
public sealed class VulnDemoController : Controller
{
    [HttpGet]
    public IActionResult Echo(string? text) => View(new VulnDemoEchoModel(text ?? string.Empty));
}

public sealed record VulnDemoEchoModel(string Text);
