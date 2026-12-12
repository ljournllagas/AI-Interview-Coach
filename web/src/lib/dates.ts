const manilaDate = new Intl.DateTimeFormat("en-PH", {
  dateStyle: "medium",
  timeZone: "Asia/Manila",
});

export function formatManilaDate(value: string): string {
  return manilaDate.format(new Date(value));
}
