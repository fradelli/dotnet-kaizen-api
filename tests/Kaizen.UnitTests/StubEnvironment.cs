using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Kaizen.UnitTests;

internal sealed class StubEnvironment(string name) : IHostEnvironment
{
    public string EnvironmentName { get; set; } = name;

    public string ApplicationName { get; set; } = "Kaizen.Api";

    public string ContentRootPath { get; set; } = string.Empty;

    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
