using Cafe.Models;
using Xunit;

namespace Cafe.Tests;

/// <summary>Юнит-тесты доменных правил предметной области.</summary>
public class ModelsTests
{

    // Стоимость позиции = количество × цена за единицу
    [Fact]
    public void OrderItem_GetSubtotal_Multiplies_Price_By_Quantity()
    {
        var item = new OrderItem { Quantity = 3, PricePerUnit = 250m };

        Assert.Equal(750m, item.GetSubtotal());
    }

}
