using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ApiProject.Tests.IntegrationTests
{
    // Integration tests run against a separate database so they never touch the real Nesspreso data.
    public class DatabaseFixture : IDisposable
    {
        private const string TestConnectionString = "Server=DESKTOP-4G5A9E;Database=Nesspreso_Tests;Trusted_Connection=True;TrustServerCertificate=True";

        public DatabaseFixture()
        {
            using NespressoContext context = CreateContext();
            context.Database.EnsureDeleted();
            context.Database.EnsureCreated();
        }

        public NespressoContext CreateContext()
        {
            DbContextOptions<NespressoContext> options = new DbContextOptionsBuilder<NespressoContext>()
                .UseSqlServer(TestConnectionString)
                .Options;
            return new NespressoContext(options);
        }

        public void Dispose()
        {
            using NespressoContext context = CreateContext();
            context.Database.EnsureDeleted();
        }
    }

    // All integration test classes share one database, so they must not run in parallel.
    [CollectionDefinition(Name)]
    public class DatabaseCollection : ICollectionFixture<DatabaseFixture>
    {
        public const string Name = "Database";
    }
}
