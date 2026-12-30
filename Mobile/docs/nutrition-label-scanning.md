# Nutrition-label scanning

A06 Product review offers **Scan with AI** when serving calories are missing. Android opens a dedicated camera with a large framing guide and instructions to include calories, serving size and servings per package. The photo is sent to the signed-in account's image-capable LLM (or the configured server default).

Review the returned calories per serving, serving-size text and optional servings per item before saving. The AI must distinguish per-serving values from per-100g/per-100ml values and leave unreadable values null. Explicit serving/package weights or volumes can be used to calculate serving calories and servings per item, including simple multipacks. Mass and volume are not mixed. Unknown servings do not default to one.

- `POST /api/products/identify-nutrition`: authenticated multipart image endpoint; returns NutritionLabelDraft.
- `PUT /api/products/{id}/nutrition`: authenticated household update; Full Control and Stash Consumer may save, Read Only may read.
- Household corrections live in `prepper.productNutrition`; the Open Food Facts catalogue is unchanged.
- Authenticated product lookup and household sync include those corrections. The phone stores the updated product in its offline snapshot. Other devices receive it on sync.
- New manually entered products retain reviewed nutrition as part of their creation request.

Shared Nutrition now includes CaloriesPerServing and ServingsPerItem while retaining existing per-100g/per-100ml nutrients. Preparedness totals multiply serving calories by servings per item and stock quantity, or use a compatible mass/volume conversion. An unknown package total remains unknown.

Photo AI and saving corrections require the API to be reachable. On failure the review remains on screen for retry. The local-model download feature remains separate and is not implemented by this change.

Android camera framing/focus still needs device verification. Compile-only validation does not produce an APK.
