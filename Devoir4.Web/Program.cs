var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// HttpClient pour appeler l'API
builder.Services.AddHttpClient("api", client =>
{
    client.BaseAddress = new Uri("http://apiservice/");
    client.Timeout = TimeSpan.FromMinutes(2);
});

builder.Services.AddControllersWithViews();

var app = builder.Build();

app.MapDefaultEndpoints();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();