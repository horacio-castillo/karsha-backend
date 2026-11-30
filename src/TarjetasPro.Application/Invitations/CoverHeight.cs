using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace TarjetasPro.Application.Invitations;

/// <summary>
/// Cuando la invitación tiene secciones, la portada (plantilla o lienzo) va en un iframe arriba de ellas
/// y tiene que avisarle a la página cuánto mide, para que todo se recorra con un solo scroll.
/// El script se agrega aquí, en el servidor, con su huella en la CSP de la portada (la CSP no deja correr nada más).
/// </summary>
public static partial class CoverHeight
{
    // Se mide también el body: con «html,body{overflow-x:hidden}» el que hace scroll es el body, no el documento.
    public const string Js = "(function(){var l=0;function s(){var b=document.body,h=Math.ceil(Math.max(document.documentElement.scrollHeight,b?b.scrollHeight:0));if(h!==l){l=h;parent.postMessage({karshaH:h},'*')}}addEventListener('load',s);if(window.ResizeObserver){var o=new ResizeObserver(s);o.observe(document.documentElement);if(document.body){o.observe(document.body);for(var i=0;i<document.body.children.length;i++)o.observe(document.body.children[i])}}s()})()";
    private static readonly string Hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Js)));

    [GeneratedRegex("(<meta[^>]+Content-Security-Policy[^>]+content=\")([^\"]*)(\")", RegexOptions.IgnoreCase)]
    private static partial Regex CspRx();

    public static string Inject(string html)
    {
        var csp = CspRx().Match(html);
        if (csp.Success)
        {
            var policy = csp.Groups[2].Value;
            policy = policy.Contains("script-src", StringComparison.Ordinal)
                ? policy.Replace("script-src", $"script-src 'sha256-{Hash}'", StringComparison.Ordinal)
                : policy + $"; script-src 'sha256-{Hash}'";
            html = string.Concat(html.AsSpan(0, csp.Groups[2].Index), policy, html.AsSpan(csp.Groups[2].Index + csp.Groups[2].Length));
        }
        var tag = $"<script>{Js}</script>";
        var end = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        return end >= 0 ? html.Insert(end, tag) : html + tag;
    }
}
