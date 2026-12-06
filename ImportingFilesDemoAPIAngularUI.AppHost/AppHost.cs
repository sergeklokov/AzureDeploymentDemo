var builder = DistributedApplication.CreateBuilder(args);

var sql = builder.AddAzureSqlServer("sql")
    .RunAsContainer(c => c.WithDataVolume().WithLifetime(ContainerLifetime.Persistent));

var phonesDB = sql.AddDatabase("Phones");

var server = builder.AddDotnetProject("server", @"..\ImportingFilesDemoAPIAngularUI.Server\ImportingFilesDemoAPIAngularUI.Server.csproj")
    .WithReference(phonesDB)
    .WaitFor(phonesDB);

builder.AddJavaScriptApp("client", @"..\importingfilesDemoapiangularui.client", "start")
    .WithHttpsEndpoint(port: 63874, isProxied: false) // https://localhost:63874/ 
    .WithUrlForEndpoint("https", url => url.DisplayText = "Open UI")
    .WithEnvironment("ASPNETCORE_URLS", server.GetEndpoint("https"))
    .WithReference(server)
    .WaitFor(server);

builder.Build().Run();
