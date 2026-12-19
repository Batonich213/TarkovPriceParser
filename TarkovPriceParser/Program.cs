using TarkovPriceParser.Interfaces;
using TarkovPriceParser.Infrastructure;
using TarkovPriceParser.Services;

namespace TarkovPriceParser;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddRazorPages();
        builder.Services.AddMemoryCache();

        builder.Services.Configure<TarkovApiOptions>(builder.Configuration.GetSection("TarkovApi"));
        builder.Services.AddHttpClient<ITarkovApiClient, TarkovDevApiClient>();
        builder.Services.AddSingleton<IFeeCalculator, FleaFeeCalculator>();
        builder.Services.AddScoped<IFlipAnalyzerService, FlipAnalyzerService>();

        var app = builder.Build();

        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Error");
            app.UseHsts();
        }

        app.UseHttpsRedirection();
        app.UseRouting();
        app.UseAuthorization();

        app.MapStaticAssets();
        app.MapRazorPages()
           .WithStaticAssets();

        app.Run();
    }
}
