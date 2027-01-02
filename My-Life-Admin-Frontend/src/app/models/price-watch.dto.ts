export interface PriceWatchDto {
  id: number;
  url: string;
  title: string;
  price: number;
  currency: string | null;
  previousPrice: number | null;
  priceChangedAt: string | null;
  checkedAt: string;
  lastError: string | null;
}
