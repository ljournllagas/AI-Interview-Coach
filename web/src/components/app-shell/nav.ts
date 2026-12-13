import {
  BriefcaseBusiness,
  ChartNoAxesCombined,
  FileUser,
  History,
  LayoutDashboard,
  MessagesSquare,
  Settings,
  type LucideIcon,
} from "lucide-react";

export type NavItem = {
  href: string;
  label: string;
  icon: LucideIcon;
  /** Also mark this item current for nested paths, e.g. /interviews/<id>. */
  match?: (pathname: string) => boolean;
};

export const navItems: readonly NavItem[] = [
  { href: "/", label: "Dashboard", icon: LayoutDashboard },
  {
    href: "/interviews/new",
    label: "New Interview",
    icon: MessagesSquare,
    match: (pathname) => pathname === "/interviews/new",
  },
  {
    href: "/interviews",
    label: "Interview History",
    icon: History,
    match: (pathname) => pathname.startsWith("/interviews") && pathname !== "/interviews/new",
  },
  {
    href: "/job-descriptions",
    label: "Job Descriptions",
    icon: BriefcaseBusiness,
    match: (pathname) => pathname.startsWith("/job-descriptions"),
  },
  {
    href: "/resumes",
    label: "Resume",
    icon: FileUser,
    match: (pathname) => pathname.startsWith("/resumes"),
  },
  {
    href: "/progress",
    label: "Progress & Insights",
    icon: ChartNoAxesCombined,
    match: (pathname) => pathname.startsWith("/progress"),
  },
  {
    href: "/settings",
    label: "Settings",
    icon: Settings,
    match: (pathname) => pathname.startsWith("/settings"),
  },
];

export function isCurrent(item: NavItem, pathname: string): boolean {
  if (item.match) return item.match(pathname);
  return pathname === item.href;
}

/** With an open session, the "new" entry resumes it instead of landing on a redirect. */
export function navFor(openInterviewId?: string | null): readonly NavItem[] {
  if (!openInterviewId) return navItems;

  return navItems.map((item) =>
    item.href === "/interviews/new"
      ? { ...item, href: `/interviews/${openInterviewId}`, label: "Resume interview" }
      : item,
  );
}

export const pageTitles: { match: (pathname: string) => boolean; title: string }[] = [
  { match: (pathname) => pathname === "/", title: "Dashboard" },
  { match: (pathname) => pathname === "/interviews/new", title: "New Interview" },
  {
    match: (pathname) => pathname.startsWith("/interviews/") && pathname !== "/interviews/new",
    title: "Interview Session",
  },
  { match: (pathname) => pathname.startsWith("/interviews"), title: "Interview History" },
  { match: (pathname) => pathname === "/job-descriptions/new", title: "New Job Description" },
  { match: (pathname) => pathname.startsWith("/job-descriptions"), title: "Job Descriptions" },
  { match: (pathname) => pathname.startsWith("/resumes"), title: "Resume" },
  { match: (pathname) => pathname.startsWith("/progress"), title: "Progress & Insights" },
  { match: (pathname) => pathname.startsWith("/settings"), title: "Settings" },
];

export function pageTitle(pathname: string): string {
  return pageTitles.find((entry) => entry.match(pathname))?.title ?? "Interview Coach";
}
