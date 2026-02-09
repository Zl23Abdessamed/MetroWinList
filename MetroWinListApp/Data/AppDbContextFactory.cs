using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using System;
using System.IO;


namespace MetroWinListDb.Data
{
    public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext(string[] args)
        {
            // 1. Configure the options just like you do in App.xaml.cs
            var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();

            // 2. Define the path. 
            // Note: This path is only used for generating the migration file structure.
            // The actual runtime path is still determined by your App.xaml.cs.
            var dbPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MetroWinList",
                "app.db"
            );

            optionsBuilder.UseSqlite($"Data Source={dbPath}");

            // 3. Return the context
            return new AppDbContext(optionsBuilder.Options);
        }
    }
}