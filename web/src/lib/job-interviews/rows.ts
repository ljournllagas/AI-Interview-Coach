import type { JobInterview } from "./types";

// en-CA writes a date as yyyy-MM-dd, the form of `interviewDate`.
const manilaDay = new Intl.DateTimeFormat("en-CA", { timeZone: "Asia/Manila" });

export function manilaToday(now = new Date()): string {
  return manilaDay.format(now);
}

export function daysBetween(from: string, to: string): number {
  return Math.round((Date.parse(to) - Date.parse(from)) / 86_400_000);
}

export function isUpcoming(row: JobInterview, today: string): boolean {
  return row.status === "planned" && row.interviewDate >= today;
}

export function isPassed(row: JobInterview, today: string): boolean {
  return row.status === "planned" && row.interviewDate < today;
}

/** Upcoming by date, then passed rows, then closed rows, both newest date first. */
export function orderRows(rows: JobInterview[], today: string): JobInterview[] {
  const rank = (row: JobInterview) => (isUpcoming(row, today) ? 0 : isPassed(row, today) ? 1 : 2);
  return [...rows].sort((a, b) => {
    const group = rank(a) - rank(b);
    if (group !== 0) return group;
    const byDate = a.interviewDate.localeCompare(b.interviewDate);
    return rank(a) === 0 ? byDate : -byDate;
  });
}

/** The row of the dashboard line. */
export function nextInterview(rows: JobInterview[], today: string): JobInterview | undefined {
  return orderRows(rows, today).find((row) => isUpcoming(row, today) && !row.jobArchived);
}
