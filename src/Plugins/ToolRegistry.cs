using Microsoft.Extensions.AI;
using DummyAgent.Plugins.RAG;
using DummyAgent.Plugins.CustomerData;
using DummyAgent.Plugins.CIS;

namespace DummyAgent.Plugins;

public class ToolRegistry(
    RAGPlugin ragPlugin,
    CustomerDataPlugin customerDataPlugin,
    CISPlugin cisPlugin)
{
    public IEnumerable<AITool> GetTools() =>
    [
        // RAG tools
        AIFunctionFactory.Create(ragPlugin.SearchKnowledge),

        // CustomerData tools
        AIFunctionFactory.Create(customerDataPlugin.GetBalance),
        AIFunctionFactory.Create(customerDataPlugin.GetPaymentHistory),
        AIFunctionFactory.Create(customerDataPlugin.GetAutoPayStatus),

        // CIS tools
        AIFunctionFactory.Create(cisPlugin.GetUsageHistory),
        AIFunctionFactory.Create(cisPlugin.GetMeterReading),
        AIFunctionFactory.Create(cisPlugin.GetRatePlan),
    ];
}
