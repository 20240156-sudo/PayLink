using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace PayLink.API.Billers;

// Every biller has one IBillerModule. AddBillers finds them all by scanning this assembly,
// so a NEW biller needs no edit in shared files (hard case 8).
public interface IBillerModule
{
    void Register(IServiceCollection services, IConfiguration config);
}
