// ИС «Кафе» — клиентские сценарии (jQuery подключается в _Layout)

// Русские сообщения клиентской валидации числовых полей
// (по умолчанию jquery-validation выдаёт их на английском).
// Сообщения заданы функциями, чтобы выводить границы с десятичной запятой (0,01)
if (window.jQuery && $.validator) {
    $.validator.messages.min = function (params) {
        return 'Введите значение ' + String(params).replace('.', ',') + ' или больше';
    };
    $.validator.messages.max = function (params) {
        return 'Введите значение ' + String(params).replace('.', ',') + ' или меньше';
    };
    $.validator.messages.range = function (params) {
        return 'Введите значение от ' + String(params[0]).replace('.', ',') +
            ' до ' + String(params[1]).replace('.', ',');
    };
}
$(function () {
    // Автоснятие/установка количества при клике по чекбоксу позиции заказа:
    // отмеченная позиция получает 1 порцию, снятая — 0
    $('.order-pick input[type="checkbox"]').each(function () {
        var $cb = $(this);
        var $qty = $cb.closest('tr').find('input[type="number"]');
        if (!$cb.prop('checked') && $qty.length) {
            $qty.val(0);
        }
        $cb.on('change', function () {
            if ($qty.length) {
                if ($cb.prop('checked') && ($qty.val() === '0' || $qty.val() === '')) {
                    $qty.val(1);
                }
                if (!$cb.prop('checked')) {
                    $qty.val(0);
                }
            }
        });
    });
});

$(function () {
    $('.order-pick input[type=number]').on('input', function () {
        $(this).closest('tr').find('input[type=checkbox]').prop('checked', this.valueAsNumber > 0);
    });
    $('#add-dish').on('change', function () {
        $('#add-price').val(this.selectedOptions[0].dataset.price);
    });
});
