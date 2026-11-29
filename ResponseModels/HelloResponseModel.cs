using System.Collections.Generic;

namespace ModernBetaPositioningSystem.ResponseModels;

public class HelloResponseModel
{
    public bool IsTracked { get; set; }
    public List<RouteResponseModel> Routes { get; set; } = new();
}
