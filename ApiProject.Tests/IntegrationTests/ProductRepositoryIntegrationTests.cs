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
    public class ProductRepositoryIntegrationTests
    {
        private readonly DatabaseFixture _fixture;

        public ProductRepositoryIntegrationTests(DatabaseFixture fixture)
        {
            _fixture = fixture;
        }

        // Seeds one category with three products. Names share a unique tag, so the name filter isolates this test's data.
        private async Task<(string tag, Category category, List<Product> products)> SeedProductsAsync()
        {
            string tag = Guid.NewGuid().ToString("N").Substring(0, 8);
            Category category = new Category { CategoryName = $"Coffee {tag}" };
            List<Product> products = new List<Product>
            {
                new Product { ProductName = $"Espresso {tag}", Description = "Strong", Price = 30, Category = category },
                new Product { ProductName = $"Lungo {tag}", Description = "Mild", Price = 25, Category = category },
                new Product { ProductName = $"Ristretto {tag}", Description = "Strong", Price = 40, Category = category }
            };
            using NespressoContext context = _fixture.CreateContext();
            context.Products.AddRange(products);
            await context.SaveChangesAsync();
            return (tag, category, products);
        }

        [Fact]
        public async Task GetAsync_FilterByName_ReturnsMatchingProductsOrderedByPriceWithCategory()
        {
            var (tag, category, _) = await SeedProductsAsync();
            using NespressoContext context = _fixture.CreateContext();
            ProductRepository productRepository = new ProductRepository(context);

            var (products, total) = await productRepository.GetAsync(tag, null, new int?[0], null, null, 1, 10);

            Assert.Equal(new int?[] { 25, 30, 40 }, products.Select(product => product.Price));
            Assert.Equal(3, total);
            Assert.All(products, product => Assert.Equal(category.CategoryName, product.Category?.CategoryName));
        }

        [Fact]
        public async Task GetAsync_DescriptionCategoryAndPriceFilters_ReturnsOnlyMatchingProducts()
        {
            var (tag, category, _) = await SeedProductsAsync();
            using NespressoContext context = _fixture.CreateContext();
            ProductRepository productRepository = new ProductRepository(context);

            var (products, total) = await productRepository.GetAsync(tag, "Strong", new int?[] { category.Id }, 35, 50, 1, 10);

            Product product = Assert.Single(products);
            Assert.Equal($"Ristretto {tag}", product.ProductName);
            Assert.Equal(1, total);
        }

        [Fact]
        public async Task GetAsync_SecondPage_ReturnsRemainingProductsAndTotalOfAllMatches()
        {
            var (tag, _, _) = await SeedProductsAsync();
            using NespressoContext context = _fixture.CreateContext();
            ProductRepository productRepository = new ProductRepository(context);

            var (products, total) = await productRepository.GetAsync(tag, null, new int?[0], null, null, 2, 2);

            Product product = Assert.Single(products);
            Assert.Equal(40, product.Price);
            Assert.Equal(3, total);
        }

        [Fact]
        public async Task GetAsync_NoMatches_ReturnsEmptyListAndZeroTotal()
        {
            using NespressoContext context = _fixture.CreateContext();
            ProductRepository productRepository = new ProductRepository(context);

            var (products, total) = await productRepository.GetAsync(Guid.NewGuid().ToString("N"), null, new int?[0], null, null, 1, 10);

            Assert.Empty(products);
            Assert.Equal(0, total);
        }

        [Fact]
        public async Task GetByIdAsync_ExistingId_ReturnsProductWithCategory()
        {
            var (_, category, seededProducts) = await SeedProductsAsync();
            using NespressoContext context = _fixture.CreateContext();
            ProductRepository productRepository = new ProductRepository(context);

            Product? product = await productRepository.GetByIdAsync(seededProducts[0].Id);

            Assert.NotNull(product);
            Assert.Equal(seededProducts[0].ProductName, product.ProductName);
            Assert.Equal(category.CategoryName, product.Category?.CategoryName);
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
