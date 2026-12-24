import {
  BookMarked,
  BookOpen,
  BriefcaseBusiness,
  ChartNoAxesCombined,
  ClipboardCheck,
  Code2,
  Dumbbell,
  FileUser,
  History,
  Layers,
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
  /** Names the item for the Product Tour. */
  tourId?: string;
};

export type NavGroup = {
  /** Visible heading; null renders the items without a visible label. */
  label: string | null;
  /** Names the list for assistive technology. */
  ariaLabel: string;
  items: readonly NavItem[];
};

export const navGroups: readonly NavGroup[] = [
  {
    label: null,
    ariaLabel: "Dashboard and Today's review",
    items: [
      {
        href: "/",
        label: "Dashboard",
        icon: LayoutDashboard,
        match: (pathname) => pathname === "/",
      },
      {
        href: "/review",
        label: "Today's review",
        icon: ClipboardCheck,
        match: (pathname) => pathname === "/review",
      },
    ],
  },
  {
    label: "Learn",
    ariaLabel: "Learn",
    items: [
      {
        href: "/career-profiles",
        tourId: "career-profiles",
        label: "Career Profiles",
        icon: Layers,
        match: (pathname) => pathname.startsWith("/career-profiles"),
      },
      {
        href: "/study",
        tourId: "study",
        label: "Study",
        icon: BookOpen,
        match: (pathname) => pathname.startsWith("/study"),
      },
      {
        href: "/glossary",
        label: "Glossary",
        icon: BookMarked,
        match: (pathname) => pathname.startsWith("/glossary"),
      },
    ],
  },
  {
    label: "Practice",
    ariaLabel: "Practice",
    items: [
      {
        href: "/drills",
        tourId: "drills",
        label: "Interview Drills",
        icon: Dumbbell,
        match: (pathname) => pathname.startsWith("/drills"),
      },
      {
        href: "/coding",
        tourId: "coding",
        label: "Coding Lab",
        icon: Code2,
        match: (pathname) => pathname.startsWith("/coding"),
      },
      {
        href: "/interviews/new",
        tourId: "new-interview",
        label: "New Interview",
        icon: MessagesSquare,
        match: (pathname) => pathname === "/interviews/new",
      },
    ],
  },
  {
    label: "Track",
    ariaLabel: "Track",
    items: [
      {
        href: "/interviews",
        label: "Interview History",
        icon: History,
        match: (pathname) => pathname.startsWith("/interviews") && pathname !== "/interviews/new",
      },
      {
        href: "/progress",
        tourId: "progress",
        label: "Progress & Insights",
        icon: ChartNoAxesCombined,
        match: (pathname) => pathname.startsWith("/progress"),
      },
    ],
  },
  {
    label: "Job search",
    ariaLabel: "Job search",
    items: [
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
    ],
  },
  {
    label: null,
    ariaLabel: "Settings",
    items: [
      {
        href: "/settings",
        label: "Settings",
        icon: Settings,
        match: (pathname) => pathname.startsWith("/settings"),
      },
    ],
  },
];

export const navItems: readonly NavItem[] = navGroups.flatMap((group) => group.items);

export function isCurrent(item: NavItem, pathname: string): boolean {
  if (item.match) return item.match(pathname);
  return pathname === item.href;
}

/** With an open session, the "new" entry resumes it instead of landing on a redirect. */
export function navGroupsFor(openInterviewId?: string | null): readonly NavGroup[] {
  if (!openInterviewId) return navGroups;

  return navGroups.map((group) => ({
    ...group,
    items: group.items.map((item) =>
      item.href === "/interviews/new"
        ? { ...item, href: `/interviews/${openInterviewId}`, label: "Resume interview" }
        : item,
    ),
  }));
}

export function navFor(openInterviewId?: string | null): readonly NavItem[] {
  return navGroupsFor(openInterviewId).flatMap((group) => group.items);
}

export const pageTitles: { match: (pathname: string) => boolean; title: string }[] = [
  { match: (pathname) => pathname === "/", title: "Dashboard" },
  { match: (pathname) => pathname === "/review", title: "Today's review" },
  { match: (pathname) => pathname.startsWith("/career-profiles"), title: "Career Profiles" },
  { match: (pathname) => pathname.startsWith("/study"), title: "Study" },
  { match: (pathname) => pathname.startsWith("/glossary"), title: "Glossary" },
  { match: (pathname) => pathname === "/interviews/new", title: "New Interview" },
  {
    match: (pathname) => pathname.startsWith("/interviews/") && pathname !== "/interviews/new",
    title: "Interview",
  },
  { match: (pathname) => pathname.startsWith("/interviews"), title: "Interview History" },
  { match: (pathname) => pathname === "/job-descriptions/new", title: "New Job Description" },
  { match: (pathname) => pathname.startsWith("/job-descriptions"), title: "Job Descriptions" },
  { match: (pathname) => pathname.startsWith("/resumes"), title: "Resume" },
  { match: (pathname) => pathname.startsWith("/coding"), title: "Coding Lab" },
  { match: (pathname) => pathname.startsWith("/drills"), title: "Interview Drills" },
  { match: (pathname) => pathname.startsWith("/practice/"), title: "Practice drill" },
  { match: (pathname) => pathname.startsWith("/progress"), title: "Progress & Insights" },
  { match: (pathname) => pathname === "/answers", title: "My Answers" },
  { match: (pathname) => pathname === "/whats-new", title: "What's new" },
  { match: (pathname) => pathname.startsWith("/settings"), title: "Settings" },
];

export function pageTitle(pathname: string): string {
  return pageTitles.find((entry) => entry.match(pathname))?.title ?? "Interview Coach";
}

/**
 * The compact header has ~96px for a title at 320, so the longest names lose their
 * qualifier there instead of being cut mid-word.
 */
export function pageShortTitle(pathname: string): string {
  if (pathname === "/") return "Home";
  if (pathname === "/review") return "Review";
  if (pathname.startsWith("/career-profiles")) return "Profiles";
  if (pathname.startsWith("/study")) return "Study";
  if (pathname === "/interviews/new") return "New";
  if (pathname === "/job-descriptions/new") return "New job";
  if (pathname.startsWith("/interviews/")) return "Interview";
  if (pathname.startsWith("/interviews")) return "History";
  if (pathname.startsWith("/job-descriptions")) return "Jobs";
  if (pathname.startsWith("/drills")) return "Drills";
  if (pathname.startsWith("/practice/")) return "Practice";
  if (pathname.startsWith("/progress")) return "Progress";
  if (pathname === "/answers") return "Answers";

  return pageTitle(pathname);
}
