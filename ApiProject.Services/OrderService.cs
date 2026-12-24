using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Repositories;
using Microsoft.Extensions.Logging;

namespace ApiProject.Services
{
    public class OrderService : IOrderService
    {
        private readonly IOrderRepository _orderRepository;
        private readonly IProductRepository _productRepository;
        private readonly ILogger<OrderService> _logger;

        public OrderService(IOrderRepository orderRepository, IProductRepository productRepository, ILogger<OrderService> logger)
        {
            _orderRepository = orderRepository;
            _productRepository = productRepository;
            _logger = logger;
        }

        public async Task<Order?> AddOrderAsync(Order order)
        {
            decimal orderSum = 0;
            foreach(var item in order.OrderItems)
            {
                if(item.ProductId == null)
                {
                    return null;
                }
                Product? product = await _productRepository.GetByIdAsync(item.ProductId.Value);
                if(product == null)
                {
                    _logger.LogWarning("Product with id {ProductId} not found for order item. OrderId: {OrderId}, UserId: {UserId}", item.ProductId, order.Id, order.UserId);
                    return null;
                }
                orderSum += (product.Price ?? 0) * (item.Quantity ?? 0);
            }
            if(order.Ordersum != orderSum)
            {
                _logger.LogWarning("The order sum was incorrect. OrderId: {OrderId},  UserId: {UserId}, The incorrect sum was: {OrderSum}, The correct sum is: {CorrectSum}", order.Id, order.UserId, order.Ordersum, orderSum);
                order.Ordersum = orderSum;
            }
            _logger.LogInformation("User placed an order. UserId: {UserId}. OrderId: {OrderId}", order.UserId, order.Id);
            return await _orderRepository.AddOrderAsync(order);
        }

        public async Task<Order?> GetByIdAsync(int id)
        {
            return await _orderRepository.GetByIdAsync(id);
        }
    }
}
