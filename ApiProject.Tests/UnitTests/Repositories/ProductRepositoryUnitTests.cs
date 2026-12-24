using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Repositories;
using Microsoft.EntityFrameworkCore;
using Moq;
using Moq.EntityFrameworkCore;

namespace ApiProject.Tests.UnitTests.Repositories
{
    public class ProductRepositoryUnitTests
    {
        private static readonly int?[] NoCategories = new int?[0];

        private readonly Mock<NespressoContext> _contextMock;
        private readonly ProductRepository _productRepository;

        // Ordered by price: Lungo (2), Espresso (1), Frother (4), Vertuo (3).
        public ProductRepositoryUnitTests()
        {
            _contextMock = new Mock<NespressoContext>(new DbContextOptions<NespressoContext>());
            _productRepository = new ProductRepository(_contextMock.Object);
            _contextMock.Setup(context => context.Products).ReturnsDbSet(new List<Product>
            {
                new Product { Id = 1, ProductName = "Espresso Capsules", Description = "Strong coffee", Price = 30, CategoryId = 1 },
                new Product { Id = 2, ProductName = "Lungo Capsules", Description = "Mild coffee", Price = 25, CategoryId = 1 },
                new Product { Id = 3, ProductName = "Vertuo Machine", Description = "Coffee machine", Price = 600, CategoryId = 2 },
                new Product { Id = 4, ProductName = "Milk Frother", Description = "Milk foam", Price = 300, CategoryId = 3 }
            });
        }

        [Fact]
        public async Task GetAsync_NoFilters_ReturnsAllProductsOrderedByPrice()
        {
            var (products, total) = await _productRepository.GetAsync(null, null, NoCategories, null, null, 1, 10);

            Assert.Equal(new[] { 2, 1, 4, 3 }, products.Select(product => product.Id));
            Assert.Equal(4, total);
        }

        [Fact]
        public async Task GetAsync_FilterByName_ReturnsProductsWhoseNameContainsText()
        {
            var (products, total) = await _productRepository.GetAsync("Capsules", null, NoCategories, null, null, 1, 10);

            Assert.Equal(new[] { 2, 1 }, products.Select(product => product.Id));
            Assert.Equal(2, total);
        }

        [Fact]
        public async Task GetAsync_FilterByDescription_ReturnsProductsWhoseDescriptionContainsText()
        {
            var (products, total) = await _productRepository.GetAsync(null, "foam", NoCategories, null, null, 1, 10);

            Assert.Equal(new[] { 4 }, products.Select(product => product.Id));
            Assert.Equal(1, total);
        }

        [Fact]
        public async Task GetAsync_FilterByCategories_ReturnsProductsInAnyOfTheCategories()
        {
            var (products, total) = await _productRepository.GetAsync(null, null, new int?[] { 1, 3 }, null, null, 1, 10);

            Assert.Equal(new[] { 2, 1, 4 }, products.Select(product => product.Id));
            Assert.Equal(3, total);
        }

        [Fact]
        public async Task GetAsync_FilterByMinPrice_ReturnsProductsAtOrAboveMinPrice()
        {
            var (products, total) = await _productRepository.GetAsync(null, null, NoCategories, 300, null, 1, 10);

            Assert.Equal(new[] { 4, 3 }, products.Select(product => product.Id));
            Assert.Equal(2, total);
        }

        [Fact]
        public async Task GetAsync_FilterByMaxPrice_ReturnsProductsAtOrBelowMaxPrice()
        {
            var (products, total) = await _productRepository.GetAsync(null, null, NoCategories, null, 30, 1, 10);

            Assert.Equal(new[] { 2, 1 }, products.Select(product => product.Id));
            Assert.Equal(2, total);
        }

        [Fact]
        public async Task GetAsync_AllFilters_ReturnsOnlyProductsMatchingEveryFilter()
        {
            var (products, total) = await _productRepository.GetAsync("Capsules", "Strong", new int?[] { 1 }, 26, 100, 1, 10);

            Assert.Equal(new[] { 1 }, products.Select(product => product.Id));
            Assert.Equal(1, total);
        }

        [Fact]
        public async Task GetAsync_SecondPage_ReturnsNextProductsAndTotalOfAllMatches()
        {
            var (products, total) = await _productRepository.GetAsync(null, null, NoCategories, null, null, 2, 3);

            Assert.Equal(new[] { 3 }, products.Select(product => product.Id));
            Assert.Equal(4, total);
        }

        [Fact]
        public async Task GetAsync_NoMatches_ReturnsEmptyListAndZeroTotal()
        {
            var (products, total) = await _productRepository.GetAsync("Tea", null, NoCategories, null, null, 1, 10);

            Assert.Empty(products);
            Assert.Equal(0, total);
        }

        [Fact]
        public async Task GetByIdAsync_ExistingId_ReturnsProduct()
        {
            Product? product = await _productRepository.GetByIdAsync(3);

            Assert.NotNull(product);
            Assert.Equal("Vertuo Machine", product.ProductName);
        }

        [Fact]
        public async Task GetByIdAsync_UnknownId_ReturnsNull()
        {
            Product? product = await _productRepository.GetByIdAsync(99);

            Assert.Null(product);
        }
    }
}
