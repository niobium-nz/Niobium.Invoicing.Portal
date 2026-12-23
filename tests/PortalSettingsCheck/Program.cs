using Microsoft.Extensions.Configuration;
using Niobium.Invoicing.Portal;

const string app = "5477d2db-2bdb-4488-9742-df4ea7c18225";
Dictionary<string, string?> Config(string tier = "test", string resource = "https://test.api.invoicing.niobium.co.nz") => new()
{
    ["Portal:Tier"] = tier, ["Portal:Application"] = app,
    ["Portal:ClientId"] = "synthetic-client", ["Portal:Resource"] = resource,
    ["Portal:AssertionIssuer"] = "issuer", ["Portal:AccessTokenIssuer"] = "service-issuer",
    ["Portal:AccessTokenAudience"] = "internal-audience"
};
PortalSettings Read(Dictionary<string,string?> config) => PortalSettings.Read(new ConfigurationBuilder().AddInMemoryCollection(config).Build());
void Require(bool condition) { if (!condition) throw new Exception("Unexpected deployment configuration"); }
void Reject(Dictionary<string,string?> config)
{
    try { Read(config); }
    catch (InvalidOperationException) { return; }
    throw new Exception("Invalid deployment configuration was accepted");
}
var test = Read(Config());
Require(test.Application == Guid.Parse(app) && test.IdentityHost == "https://test.api.identity.niobium.co.nz"
    && test.PlatformHost == "https://test.api.invoicing.niobium.co.nz" && test.AccessTokenAudience == "internal-audience");
var prod = Read(Config("prod", "https://api.invoicing.niobium.co.nz"));
Require(prod.IdentityHost == "https://api.identity.niobium.co.nz" && prod.PlatformHost == "https://api.invoicing.niobium.co.nz");
Reject(Config("test", "https://api.invoicing.niobium.co.nz"));
Reject(Config("prod"));
Reject(Config("development"));
Reject(Config("test", "https://test.api.invoicing.niobium.co.nz/token"));
foreach (string key in Config().Keys)
{
    var missing = Config(); missing.Remove(key); Reject(missing);
}
var emptyApp = Config(); emptyApp["Portal:Application"] = Guid.Empty.ToString("D"); Reject(emptyApp);
var badClient = Config(); badClient["Portal:ClientId"] = "bad client"; Reject(badClient);
const string origin = "https://portal.example.invalid/";
Require(PortalNavigation.ReturnDestination(origin, "https://portal.example.invalid/invoices") == "invoices");
Require(PortalNavigation.ReturnDestination(origin, "/invoices/42?test=1") == "invoices/42?test=1");
Require(PortalNavigation.ReturnDestination(origin, "https://other.example.invalid/") == "customers");
Require(PortalNavigation.ReturnDestination(origin, "//other.example.invalid/") == "customers");
Require(PortalNavigation.ReturnDestination(origin, "login?returnUrl=customers") == "customers");
Console.WriteLine("Portal deployment configuration: all positive and negative checks passed.");
