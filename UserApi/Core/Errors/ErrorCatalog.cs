namespace UserApi.Core.Errors;

public static class ErrorCatalog
{
    public static IReadOnlyDictionary<string, ErrorDefinition> All =>
        new Dictionary<string, ErrorDefinition>()
        {
            { WalletErrors.NotFound.Code, WalletErrors.NotFound },
            { WalletErrors.InsufficientBalance.Code, WalletErrors.InsufficientBalance },

            { PaymentErrors.NotFound.Code, PaymentErrors.NotFound },
            { PaymentErrors.RefundNotFound.Code, PaymentErrors.RefundNotFound },
            { PaymentErrors.RefundStateInvalid.Code, PaymentErrors.RefundStateInvalid },
            { PaymentErrors.IdempotencyKeyInvalid.Code, PaymentErrors.IdempotencyKeyInvalid },
            { PaymentErrors.NotVerified.Code, PaymentErrors.NotVerified },

            { OrderErrors.NotFound.Code, OrderErrors.NotFound },
            { OrderErrors.AlreadyPaid.Code, OrderErrors.AlreadyPaid },
            { OrderErrors.InvalidAmount.Code, OrderErrors.InvalidAmount },
            { OrderErrors.NoItems.Code, OrderErrors.NoItems },

            { FulfillmentErrors.StateSyncFailed.Code, FulfillmentErrors.StateSyncFailed },
            { FulfillmentErrors.ProductNotSynced.Code, FulfillmentErrors.ProductNotSynced },

            { AuthErrors.InvalidToken.Code, AuthErrors.InvalidToken },
            { AuthErrors.AccessDenied.Code, AuthErrors.AccessDenied },
            { AuthErrors.UserNotFound.Code, AuthErrors.UserNotFound },
            { AuthErrors.InvalidCredentials.Code, AuthErrors.InvalidCredentials },
            { AuthErrors.RefreshTokenInvalid.Code, AuthErrors.RefreshTokenInvalid },
            { AuthErrors.RefreshTokenExpired.Code, AuthErrors.RefreshTokenExpired },
            { AuthErrors.RefreshTokenReuseDetected.Code, AuthErrors.RefreshTokenReuseDetected },
            { AuthErrors.SessionNotFound.Code, AuthErrors.SessionNotFound },
            { CardErrors.InvalidNumber.Code, CardErrors.InvalidNumber },
            { CardErrors.InvalidExpirationDate.Code, CardErrors.InvalidExpirationDate },
            { CardErrors.BankPrefixNotFound.Code, CardErrors.BankPrefixNotFound },
            { CardErrors.AlreadyExists.Code, CardErrors.AlreadyExists },
            { CardErrors.NotFound.Code, CardErrors.NotFound },
            { ContactErrors.NotFound.Code, ContactErrors.NotFound },
            { ProductErrors.SkuRequired.Code, ProductErrors.SkuRequired },
            { ProductErrors.NameFaRequired.Code, ProductErrors.NameFaRequired },
            { ProductErrors.CategoryRequired.Code, ProductErrors.CategoryRequired },
            { ProductErrors.UnitRequired.Code, ProductErrors.UnitRequired },
            { ProductErrors.DuplicateSku.Code, ProductErrors.DuplicateSku },
            { ProductErrors.CategoryNotFound.Code, ProductErrors.CategoryNotFound },
            { ProductErrors.UnitNotFound.Code, ProductErrors.UnitNotFound },
            { ProductErrors.BrandNotFound.Code, ProductErrors.BrandNotFound },
            { ProductErrors.PriceListPairRequired.Code, ProductErrors.PriceListPairRequired },
            { ProductErrors.PriceListNotFound.Code, ProductErrors.PriceListNotFound },
            { ProductErrors.InvalidPrice.Code, ProductErrors.InvalidPrice },
            { ProductErrors.InitialInventoryRequired.Code, ProductErrors.InitialInventoryRequired },
            { ProductErrors.StoreNotFound.Code, ProductErrors.StoreNotFound },
            { ProductErrors.SupplierNotFound.Code, ProductErrors.SupplierNotFound },
        };
}
