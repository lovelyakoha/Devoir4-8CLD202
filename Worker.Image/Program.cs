var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<Worker_Image.Worker>();
var host = builder.Build();
host.Run();