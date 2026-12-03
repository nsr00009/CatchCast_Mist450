using CatchCast_Mist450.Models;
using Microsoft.EntityFrameworkCore;

namespace CatchCast_Mist450.Data;

// The database: one table of catches, one table of partner listings.
public class CatchCastContext : DbContext
{
    public CatchCastContext(DbContextOptions<CatchCastContext> options) : base(options)
    {
    }

    public DbSet<FishCatch> FishCatches => Set<FishCatch>();

    public DbSet<Offer> Offers => Set<Offer>();
}
