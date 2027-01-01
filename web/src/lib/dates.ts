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
  // The server's and the browser's ICU can differ in the space before PM: one form avoids a mismatch.
  return manilaDateTime.format(new Date(value)).replace(/\u202f/g, " ");
}
