export interface WishlistMembership {
  gameId: string;
  addedAt: string;
}

export interface WishlistGameSummary {
  title: string;
  coverImageUrl: string | null;
  price: string;
  currency: string;
  discountPercent: number;
}

export interface WishlistItem extends WishlistMembership {
  game: WishlistGameSummary | null;
}

export interface WishlistStatusResponse {
  savedGameIds: string[];
}
