namespace EnterpriseRbac.Application.Helpers;

public static class FieldMaskingHelper
{
    /// <summary>
    /// Masks a 15-char CNIC (e.g. 61101-4829103-2 -> *****-****103-2).
    /// </summary>
    public static string MaskCnic(string? cnic, bool unmasked)
    {
        if (string.IsNullOrWhiteSpace(cnic)) return string.Empty;
        if (unmasked) return cnic;

        var parts = cnic.Split('-');
        if (parts.Length == 3 && parts[1].Length >= 3)
        {
            var lastThree = parts[1][^3..];
            return $"*****-****{lastThree}-{parts[2]}";
        }

        return cnic.Length > 4
            ? new string('*', cnic.Length - 4) + cnic[^4..]
            : "****";
    }

    /// <summary>
    /// Masks a bank account / IBAN (e.g. PK36MEZN0003010104567890 -> PK****************7890).
    /// </summary>
    public static string MaskBankAccount(string? accountNumber, bool unmasked)
    {
        if (string.IsNullOrWhiteSpace(accountNumber)) return string.Empty;
        if (unmasked) return accountNumber;

        if (accountNumber.Length <= 6)
            return new string('*', accountNumber.Length);

        var prefix = accountNumber[..2];
        var suffix = accountNumber[^4..];
        var stars = new string('*', accountNumber.Length - 6);
        return $"{prefix}{stars}{suffix}";
    }
}
