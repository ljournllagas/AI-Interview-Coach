const manilaDate = new Intl.DateTimeFormat("en-PH", {
  dateStyle: "medium",
  timeZone: "Asia/Manila",
});

export function formatManilaDate(value: string): string {
  return manilaDate.format(new Date(value));
}

const manilaDateTime = new Intl.DateTimeFormat("en-PH", {
  dateStyle: "medium",
  timeStyle: "short",
  timeZone: "Asia/Manila",
});

export function formatManilaDateTime(value: string): string {
  return manilaDateTime.format(new Date(value));
}
