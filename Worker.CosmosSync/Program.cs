using Worker_CosmosSync;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<Worker_CosmosSync.Worker>();
var host = builder.Build();
host.Run();