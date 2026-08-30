namespace Domain.Enums
{
    public enum EntryType
    {
        Credit = 1,
        Debit = 2
    }

    public static class EntryTypeExtensions
    {
        // Método de extensão performático sem alocação dinâmica de strings
        public static string ToDbString(this EntryType type) => type switch
        {
            EntryType.Credit => "CREDIT",
            EntryType.Debit => "DEBIT",
            _ => throw new ArgumentOutOfRangeException(nameof(type), "Tipo de lançamento inválido.")
        };
    }
}
