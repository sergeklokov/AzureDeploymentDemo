var builder = DistributedApplication.CreateBuilder(args);

var sql = builder.AddAzureSqlServer("sql")
    .RunAsContainer(c => c.WithDataVolume().WithLifetime(ContainerLifetime.Persistent));

var phonesDB = sql.AddDatabase("Phones");

var server = builder.AddDotnetProject("server", @"..\ImportingFilesDemoAPIAngularUI.Server\ImportingFilesDemoAPIAngularUI.Server.csproj")
    .WithReference(phonesDB)
    .WaitFor(phonesDB)
    .WithExternalHttpEndpoints(); // public URL in Azure Container Apps

// Angular dev server (ng serve) runs only locally.
// When published/deployed, the Server project builds Angular into wwwroot and serves the UI itself.
if (builder.ExecutionContext.IsRunMode)
{
    builder.AddJavaScriptApp("client", @"..\importingfilesdemoapiangularui.client", "start")
        .WithHttpsEndpoint(port: 63874, isProxied: false) // https://localhost:63874/
        .WithUrlForEndpoint("https", url => url.DisplayText = "Open UI")
        .WithEnvironment("ASPNETCORE_URLS", server.GetEndpoint("https"))
        .WithReference(server)
        .WaitFor(server);
}

builder.Build().Run();
