using MVC.Business;
using MVC.Data;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddDbContext<MVC.Data.ApplicationDbContextNoSQL>();
builder.Services.AddScoped<IRepositoryAPI, EFRepositoryAPINoSQL>();

// Enregistrer les Business controllers
builder.Services.AddScoped<BlobController>();
builder.Services.AddScoped<ServiceBusController>();
builder.Services.AddScoped<EventHubController>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();