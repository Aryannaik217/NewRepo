using Microsoft.AspNetCore.Razor.TagHelpers;
using Intern_Managment.Services;
using System;

namespace Intern_Managment.TagHelpers
{
    /// <summary>
    /// Sets href="/s/{token}" for anchors that have enc-controller & enc-action,
    /// but never throws — falls back to existing href or javascript:void(0).
    /// </summary>
    [HtmlTargetElement("a", Attributes = "enc-controller,enc-action")]
    public class EncryptedAnchorTagHelper : TagHelper
    {
        private readonly IEncryptedRouteService _enc;

        public EncryptedAnchorTagHelper(IEncryptedRouteService enc)
        {
            _enc = enc ?? throw new ArgumentNullException(nameof(enc));
        }

        [HtmlAttributeName("enc-controller")]
        public string Controller { get; set; } = string.Empty;

        [HtmlAttributeName("enc-action")]
        public string Action { get; set; } = string.Empty;

        // preserve any existing href attribute if supplied
        [HtmlAttributeName("href")]
        public string? ExistingHref { get; set; }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            // Validate inputs
            if (string.IsNullOrWhiteSpace(Controller) || string.IsNullOrWhiteSpace(Action))
            {
                base.Process(context, output);
                return;
            }

            try
            {
                // Try to resolve token without throwing
                if (_enc.TryResolveToken(_enc.GetToken(Controller, Action), out var _))
                {
                    // This line won't execute normally because GetToken throws if missing.
                    // So instead call TryResolveToken differently below.
                }

                // Better approach: try GetToken in a safe way using Try pattern:
                if (TryGetTokenSafely(Controller, Action, out var token))
                {
                    var shortPath = "/s/" + token;
                    output.Attributes.SetAttribute("href", shortPath);
                }
                else
                {
                    // fallback: preserve existing href if present, otherwise harmless default
                    if (!string.IsNullOrEmpty(ExistingHref))
                        output.Attributes.SetAttribute("href", ExistingHref);
                    else
                        output.Attributes.SetAttribute("href", "javascript:void(0)");
                }
            }
            catch
            {
                // Very defensive fallback
                if (!string.IsNullOrEmpty(ExistingHref))
                    output.Attributes.SetAttribute("href", ExistingHref);
                else
                    output.Attributes.SetAttribute("href", "javascript:void(0)");
            }

            base.Process(context, output);
        }

        // Use TryResolveToken without depending on GetPath/GetToken exceptions.
        private bool TryGetTokenSafely(string controller, string action, out string token)
        {
            token = string.Empty;
            try
            {
                // IEncryptedRouteService exposes GetToken (throws) and TryResolveToken (token->route).
                // We need the inverse: route -> token — but EncryptedRouteService holds that mapping,
                // so we'll attempt GetToken and catch if it throws, or better have the service expose
                // a TryGetToken method. If not available, call GetToken in try/catch.

                token = _enc.GetToken(controller, action);
                return !string.IsNullOrEmpty(token);
            }
            catch
            {
                token = string.Empty;
                return false;
            }
        }
    }
}
