using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Repositories;

namespace ApiProject.Tests.IntegrationTests
{
    [Collection(DatabaseCollection.Name)]
    public class CategoryRepositoryIntegrationTests
    {
        private readonly DatabaseFixture _fixture;

        public CategoryRepositoryIntegrationTests(DatabaseFixture fixture)
        {
            _fixture = fixture;
        }

        [Fact]
        public async Task GetAsync_CategoriesInDatabase_ReturnsSeededCategories()
        {
            string coffeeName = $"Coffee-{Guid.NewGuid():N}".Substring(0, 20);
            string machinesName = $"Machines-{Guid.NewGuid():N}".Substring(0, 20);
            using (NespressoContext seedContext = _fixture.CreateContext())
            {
                seedContext.Categories.AddRange(new Category { CategoryName = coffeeName }, new Category { CategoryName = machinesName });
                await seedContext.SaveChangesAsync();
            }
            using NespressoContext context = _fixture.CreateContext();
            CategoryRepository categoryRepository = new CategoryRepository(context);

            IEnumerable<Category> categories = await categoryRepository.GetAsync();

            List<string?> categoryNames = categories.Select(category => category.CategoryName).ToList();
            Assert.Contains(coffeeName, categoryNames);
            Assert.Contains(machinesName, categoryNames);
        }
    }
}
