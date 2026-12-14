/** Pesos at the precision the budget and dashboard screens talk in. */
export const pesos = new Intl.NumberFormat("en-PH", {
  style: "currency",
  currency: "PHP",
  maximumFractionDigits: 0,
});
