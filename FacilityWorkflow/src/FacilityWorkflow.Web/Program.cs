using FacilityWorkflow.Core;
using FacilityWorkflow.Web.Components;
using Syncfusion.Blazor;

var builder = WebApplication.CreateBuilder(args);

// Set the key with user secrets or an environment variable. Never commit it. See README.
var licenseKey = builder.Configuration["SyncfusionLicenseKey"];
if (!string.IsNullOrWhiteSpace(licenseKey))
    Syncfusion.Licensing.SyncfusionLicenseProvider.RegisterLicense(licenseKey);

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
// Exported images travel from the browser over SignalR, whose default limit is 32 KB.
builder.Services.AddSignalR(options => options.MaximumReceiveMessageSize = 10 * 1024 * 1024);
builder.Services.AddSyncfusionBlazor();
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");

var folder = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "workflows");
builder.Services.AddSingleton<IWorkflowRepository>(new JsonWorkflowRepository(folder));
// Integration boundary: replace this line with a customer API adapter later.
builder.Services.AddSingleton<IFacilityDataSource, MockFacilityDataSource>();

var app = builder.Build();

var repository = app.Services.GetRequiredService<IWorkflowRepository>();
if (await repository.LoadAsync("hvacRepair") is null)
    await repository.SaveAsync(SampleWorkflows.HvacRepair());

app.UseRequestLocalization(Languages.Options);
app.UseAntiforgery();
app.MapStaticAssets();
app.MapGet("/language/{culture}", Languages.Switch);
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
