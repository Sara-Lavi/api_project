using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ApiProject.Tests.IntegrationTests
{
    [Collection(DatabaseCollection.Name)]
    public class ProductRepositoryIntegrationTests : IAsyncLifetime
    {
        private static readonly int?[] NoCategories = new int?[0];

        private readonly DatabaseFixture _fixture;
        private Category _coffee = null!;
        private Category _machines = null!;
        private Category _accessories = null!;
        private Product _espresso = null!;
        private Product _lungo = null!;
        private Product _vertuo = null!;
        private Product _frother = null!;

        public ProductRepositoryIntegrationTests(DatabaseFixture fixture)
        {
            _fixture = fixture;
        }

        // Each test starts from the same four products, so a single filter can be tested on its own.
        // Safe because the Database collection runs integration tests one at a time.
        public async Task InitializeAsync()
        {
            using NespressoContext context = _fixture.CreateContext();
            await context.OrderItems.ExecuteDeleteAsync();
            await context.Products.ExecuteDeleteAsync();

            _coffee = new Category { CategoryName = "Coffee" };
            _machines = new Category { CategoryName = "Machines" };
            _accessories = new Category { CategoryName = "Accessories" };
            _espresso = new Product { ProductName = "Espresso Capsules", Description = "Strong coffee", Price = 30, Category = _coffee };
            _lungo = new Product { ProductName = "Lungo Capsules", Description = "Mild coffee", Price = 25, Category = _coffee };
            _vertuo = new Product { ProductName = "Vertuo Machine", Description = "Coffee machine", Price = 600, Category = _machines };
            _frother = new Product { ProductName = "Milk Frother", Description = "Milk foam", Price = 300, Category = _accessories };
            context.Products.AddRange(_espresso, _lungo, _vertuo, _frother);
            await context.SaveChangesAsync();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        private async Task<(IEnumerable<Product> products, int total)> GetAsync(string? name, string? desc, int?[] categoriesId, int? minPrice, int? maxPrice, int position = 1, int skip = 10)
        {
            using NespressoContext context = _fixture.CreateContext();
            ProductRepository productRepository = new ProductRepository(context);
            return await productRepository.GetAsync(name, desc, categoriesId, minPrice, maxPrice, position, skip);
        }

        private static IEnumerable<string?> NamesOf(IEnumerable<Product> products)
        {
            return products.Select(product => product.ProductName);
        }

        [Fact]
        public async Task GetAsync_NoFilters_ReturnsAllProductsOrderedByPriceWithCategory()
        {
            var (products, total) = await GetAsync(null, null, NoCategories, null, null);

            Assert.Equal(new[] { "Lungo Capsules", "Espresso Capsules", "Milk Frother", "Vertuo Machine" }, NamesOf(products));
            Assert.Equal(4, total);
            Assert.All(products, product => Assert.NotNull(product.Category));
        }

        [Fact]
        public async Task GetAsync_FilterByName_ReturnsProductsWhoseNameContainsText()
        {
            var (products, total) = await GetAsync("Capsules", null, NoCategories, null, null);

            Assert.Equal(new[] { "Lungo Capsules", "Espresso Capsules" }, NamesOf(products));
            Assert.Equal(2, total);
        }

        [Fact]
        public async Task GetAsync_FilterByDescription_ReturnsProductsWhoseDescriptionContainsText()
        {
            var (products, total) = await GetAsync(null, "foam", NoCategories, null, null);

            Assert.Equal(new[] { "Milk Frother" }, NamesOf(products));
            Assert.Equal(1, total);
        }

        [Fact]
        public async Task GetAsync_FilterByCategories_ReturnsProductsInAnyOfTheCategories()
        {
            var (products, total) = await GetAsync(null, null, new int?[] { _coffee.Id, _accessories.Id }, null, null);

            Assert.Equal(new[] { "Lungo Capsules", "Espresso Capsules", "Milk Frother" }, NamesOf(products));
            Assert.Equal(3, total);
        }

        [Fact]
        public async Task GetAsync_FilterByMinPrice_ReturnsProductsAtOrAboveMinPrice()
        {
            var (products, total) = await GetAsync(null, null, NoCategories, 300, null);

            Assert.Equal(new[] { "Milk Frother", "Vertuo Machine" }, NamesOf(products));
            Assert.Equal(2, total);
        }

        [Fact]
        public async Task GetAsync_FilterByMaxPrice_ReturnsProductsAtOrBelowMaxPrice()
        {
            var (products, total) = await GetAsync(null, null, NoCategories, null, 30);

            Assert.Equal(new[] { "Lungo Capsules", "Espresso Capsules" }, NamesOf(products));
            Assert.Equal(2, total);
        }

        [Fact]
        public async Task GetAsync_AllFilters_ReturnsOnlyProductsMatchingEveryFilter()
        {
            var (products, total) = await GetAsync("Capsules", "Strong", new int?[] { _coffee.Id }, 26, 100);

            Assert.Equal(new[] { "Espresso Capsules" }, NamesOf(products));
            Assert.Equal(1, total);
        }

        [Fact]
        public async Task GetAsync_SecondPage_ReturnsRemainingProductsAndTotalOfAllMatches()
        {
            var (products, total) = await GetAsync(null, null, NoCategories, null, null, position: 2, skip: 3);

            Assert.Equal(new[] { "Vertuo Machine" }, NamesOf(products));
            Assert.Equal(4, total);
        }

        [Fact]
        public async Task GetAsync_NoMatches_ReturnsEmptyListAndZeroTotal()
        {
            var (products, total) = await GetAsync("Tea", null, NoCategories, null, null);

            Assert.Empty(products);
            Assert.Equal(0, total);
        }

        [Fact]
        public async Task GetByIdAsync_ExistingId_ReturnsProductWithCategory()
        {
            using NespressoContext context = _fixture.CreateContext();
            ProductRepository productRepository = new ProductRepository(context);

            Product? product = await productRepository.GetByIdAsync(_vertuo.Id);

            Assert.NotNull(product);
            Assert.Equal("Vertuo Machine", product.ProductName);
            Assert.Equal("Machines", product.Category?.CategoryName);
        }

        [Fact]
        public async Task GetByIdAsync_UnknownId_ReturnsNull()
        {
            using NespressoContext context = _fixture.CreateContext();
            ProductRepository productRepository = new ProductRepository(context);

            Product? product = await productRepository.GetByIdAsync(999999);

            Assert.Null(product);
        }
    }
}
