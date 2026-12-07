using System;
using Newtonsoft.Json.Linq;

namespace OniMcp.Tools
{
    // Shared typed reads for bounded sandbox mutation inputs. No Unity state.
    internal static class SandboxOperationValues
    {
        internal static float Number(JObject op, string field, float? fallback, float minimum, float maximum)
        {
            JToken token = op[field];
            if (token == null)
            {
                if (fallback.HasValue) return fallback.Value;
                throw new ArgumentException(field + " is required.");
            }
            if (token.Type != JTokenType.Integer && token.Type != JTokenType.Float)
                throw new ArgumentException(field + " must be a JSON number.");
            double value = token.Value<double>();
            if (double.IsNaN(value) || double.IsInfinity(value) || value < minimum || value > maximum)
                throw new ArgumentException(field + " must be finite and between " + minimum + " and " + maximum + ".");
            return (float)value;
        }

        internal static int Integer(JObject op, string field, int? fallback = null)
        {
            JToken token = op[field];
            if (token == null && fallback.HasValue) return fallback.Value;
            if (token == null || token.Type != JTokenType.Integer)
                throw new ArgumentException(field + " must be a JSON integer.");
            return token.Value<int>();
        }

        internal static bool Boolean(JObject op, string field, bool fallback)
        {
            JToken token = op[field];
            if (token == null) return fallback;
            if (token.Type != JTokenType.Boolean)
                throw new ArgumentException(field + " must be a JSON boolean.");
            return token.Value<bool>();
        }

    }
}
