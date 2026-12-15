namespace Cafe;

public static class BuildFlags
{
#if DEBUG
    public const bool IsDebug = true;
    public const string AdminEmail = "admin@cafe.ru", AdminPassword = "Admin_123";
    public const string CashierEmail = "cashier@cafe.ru", CashierPassword = "Cashier_123";
#else
    public const bool IsDebug = false;
    public const string AdminEmail = "", AdminPassword = "";
    public const string CashierEmail = "", CashierPassword = "";
#endif
}
