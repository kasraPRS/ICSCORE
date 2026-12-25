namespace UserApi.Core.Interfaces;

public interface ICardFingerprintService
{
    string Compute(string normalizedCardNumber);
}
