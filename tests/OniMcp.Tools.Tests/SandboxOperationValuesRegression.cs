using System;
using Newtonsoft.Json.Linq;

namespace OniMcp.Tools
{
    internal static class SandboxOperationValuesRegression
    {
        internal static int Run()
        {
            int checks = 0;
            foreach (object value in new object[] { 1, 30, 1.5 })
            {
                float actual = SandboxOperationValues.Number(new JObject { ["rate"] = JToken.FromObject(value) }, "rate", null, 1, 30);
                if (actual != Convert.ToSingle(value)) throw new InvalidOperationException("Numeric input changed value.");
                checks++;
            }
            foreach (object value in new object[] { double.NaN, double.PositiveInfinity,
                double.NegativeInfinity, 0.9, 30.1, true, "2" })
                Reject(ref checks, () => SandboxOperationValues.Number(new JObject { ["rate"] = JToken.FromObject(value) }, "rate", null, 1, 30));
            Reject(ref checks, () => SandboxOperationValues.Number(new JObject(), "rate", null, 1, 30));
            Reject(ref checks, () => SandboxOperationValues.Number(new JObject { ["rate"] = JValue.CreateNull() }, "rate", null, 1, 30));
            if (SandboxOperationValues.Number(new JObject(), "temperatureK", 298.15f, 1, 10000) != 298.15f)
                throw new InvalidOperationException("Missing optional temperature lost its default.");
            checks++;

            foreach (int value in new[] { 0, 58, int.MaxValue })
            {
                if (SandboxOperationValues.Integer(new JObject { ["x"] = value }, "x") != value)
                    throw new InvalidOperationException("Integer input changed value.");
                checks++;
            }
            foreach (object value in new object[] { 1.5, true, "2", (long)int.MaxValue + 1 })
                Reject(ref checks, () => SandboxOperationValues.Integer(new JObject { ["x"] = JToken.FromObject(value) }, "x"));
            Reject(ref checks, () => SandboxOperationValues.Integer(new JObject(), "x"));
            if (SandboxOperationValues.Integer(new JObject(), "x1", 58) != 58)
                throw new InvalidOperationException("Missing rectangle end lost its default.");
            checks++;

            foreach (bool value in new[] { true, false })
            {
                if (SandboxOperationValues.Boolean(new JObject { ["all"] = value }, "all", !value) != value)
                    throw new InvalidOperationException("Boolean input changed value.");
                checks++;
            }
            foreach (object value in new object[] { "true", 1, 0 })
                Reject(ref checks, () => SandboxOperationValues.Boolean(new JObject { ["all"] = JToken.FromObject(value) }, "all", false));
            if (!SandboxOperationValues.Boolean(new JObject(), "keepPrintingPod", true))
                throw new InvalidOperationException("Missing printing pod flag lost its protective default.");
            return checks + 1;
        }

        private static void Reject(ref int checks, Action action)
        {
            try { action(); }
            catch (ArgumentException) { checks++; return; }
            catch (OverflowException) { checks++; return; }
            throw new InvalidOperationException("Malformed sandbox mutation value was accepted.");
        }
    }
}
