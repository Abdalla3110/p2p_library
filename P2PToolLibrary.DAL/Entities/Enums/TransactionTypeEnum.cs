namespace DAL.Models.Entities.Enums;

public enum TransactionTypeEnum
{
    Payment,
    Deposit,
    Refund,
    Credit,
    Fine,
    Commission,
    Reversal,
    EscrowHold,
    EscrowRelease,
    DebtPayment,
    PlatformFund,
    Payout
}
