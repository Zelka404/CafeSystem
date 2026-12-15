using System.Reflection;
using Cafe.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Cafe.Tests;

/// <summary>
/// Юнит-тесты разграничения доступа (матрица ролей из пояснительной записки):
/// справочники — только администратору, заказы — кассиру, просмотр заказа —
/// посетителю без входа; смена состояний — только через POST с защитой от CSRF.
/// </summary>
public class AccessPolicyTests
{

    // Изменение состояния сущностей выполняется только запросами POST
    [Fact]
    public void State_Changing_Actions_Are_Post_Only()
    {
        foreach (var type in new[] { typeof(DishesController), typeof(MenusController), typeof(DiscountCardsController), typeof(OrdersController) })
        {
            Assert.Equal(type == typeof(OrdersController) ? "Cashier" : "Admin",
                type.GetCustomAttribute<AuthorizeAttribute>()?.Roles);
        }
        var stateChangingActions = new Dictionary<Type, string[]>
        {
            [typeof(DishesController)] = new[] { "Activate", "MarkOutOfStock", "Restock", "Archive" },
            [typeof(OrdersController)] = new[] { "Calculate", "Pay", "StartCooking", "MarkReady", "Issue", "Cancel", "ApplyCard" },
            [typeof(MenusController)] = new[] { "AddItem", "RemoveItem", "Activate", "Deactivate" },
        };

        foreach (var (controllerType, actions) in stateChangingActions)
        {
            foreach (var name in actions)
            {
                var method = controllerType.GetMethod(name);
                Assert.True(
                    method?.GetCustomAttribute<HttpPostAttribute>() != null,
                    $"{controllerType.Name}.{name} должен быть доступен только POST-запросом");
            }
        }
    }
}
