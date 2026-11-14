/** Public bootstrap contract. No secrets, private data, or invented store policies. */
export interface StoreBootstrap {
  brandName: string;
  currency: 'PKR';
  countryCode: 'PK';
  paymentMethods: readonly ['CashOnDelivery'];
  catalogPublished: boolean;
  logoUrl: string | null;
}
