import { Button as ButtonPrimitive } from "@base-ui/react/button";
import { cva, type VariantProps } from "class-variance-authority";
import { cn } from "cn";
import Link from "next/link";
import type { ComponentProps } from "react";

const buttonVariants = cva(
  "group/button inline-flex shrink-0 items-center justify-center gap-2 rounded-field border border-transparent bg-clip-padding text-sm font-semibold whitespace-nowrap transition-[background-color,border-color,color,transform] duration-200 outline-none select-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background disabled:pointer-events-none disabled:opacity-50 active:scale-[0.985] aria-invalid:border-destructive [&_svg]:pointer-events-none [&_svg]:shrink-0 [&_svg:not([class*='size-'])]:size-4",
  {
    variants: {
      variant: {
        default: "bg-primary text-primary-foreground shadow-[var(--shadow-action)] hover:bg-primary-hover active:bg-[var(--brand-primary-pressed)] disabled:bg-[var(--palette-neutral-200)] disabled:text-[var(--palette-neutral-600)] disabled:opacity-100 disabled:shadow-none disabled:active:scale-100 dark:bg-primary dark:[background-image:linear-gradient(100deg,var(--palette-mint-400),var(--palette-cyan-400))] dark:text-[var(--palette-neutral-950)] dark:hover:brightness-110 dark:disabled:bg-[var(--palette-neutral-800)] dark:disabled:bg-none dark:disabled:text-stage-muted",
        stage:
          "bg-[linear-gradient(100deg,var(--palette-mint-400),var(--palette-cyan-300))] text-[var(--palette-neutral-950)] shadow-[var(--shadow-stage-action)] hover:brightness-105 active:brightness-95 disabled:bg-[var(--palette-neutral-800)] disabled:bg-none disabled:text-stage-muted disabled:opacity-100 disabled:shadow-none disabled:active:scale-100",
        stageGhost:
          "border-white/15 bg-white/[0.04] text-stage-text hover:border-white/30 hover:bg-white/[0.09] hover:text-white focus-visible:ring-stage-mint-strong focus-visible:ring-offset-stage-from",
        // aria-pressed="true" (a chosen rating, an on toggle) gets a selected look: primary border with an
        // inset ring (2px, no layout shift) on the primary-subtle fill, in light and dark.
        outline:
          "border-border-control bg-surface text-text-primary hover:border-primary/45 hover:bg-primary-subtle hover:text-text-primary aria-pressed:border-primary aria-pressed:bg-primary-subtle aria-pressed:inset-ring-1 aria-pressed:inset-ring-primary aria-pressed:hover:border-primary",
        secondary: "bg-surface text-text-primary border-border-control hover:bg-primary-subtle",
        ghost: "text-text-secondary hover:bg-primary-subtle hover:text-text-primary",
        destructive:
          "bg-danger text-white shadow-[var(--shadow-danger-action)] hover:bg-danger/90 disabled:bg-[var(--palette-neutral-200)] disabled:text-[var(--palette-neutral-600)] disabled:opacity-100 disabled:shadow-none disabled:active:scale-100 dark:text-[var(--palette-neutral-950)] dark:disabled:bg-[var(--palette-neutral-800)] dark:disabled:text-stage-muted",
        destructiveOutline:
          "border-danger/40 bg-surface text-danger hover:border-danger/60 hover:bg-danger/5 hover:text-danger",
        link: "text-primary underline-offset-4 hover:underline",
      },
      size: {
        default: "h-11 px-5",
        sm: "h-11 px-3.5 text-sm",
        lg: "h-12 px-6 text-base",
        icon: "size-11",
        "icon-xs": "size-11",
        "icon-sm": "size-11",
        "icon-lg": "size-11",
      },
    },
    defaultVariants: {
      variant: "default",
      size: "default",
    },
  },
);

function Button({
  className,
  variant = "default",
  size = "default",
  ...props
}: ButtonPrimitive.Props & VariantProps<typeof buttonVariants>) {
  return (
    <ButtonPrimitive
      data-slot="button"
      className={cn(buttonVariants({ variant, size, className }))}
      {...props}
    />
  );
}

/** A link that carries the Button's shape, states and focus treatment. */
function LinkButton({
  className,
  variant = "default",
  size = "default",
  ...props
}: ComponentProps<typeof Link> & VariantProps<typeof buttonVariants>) {
  return (
    <Link
      data-slot="button"
      className={cn(buttonVariants({ variant, size, className }))}
      {...props}
    />
  );
}

export { Button, buttonVariants, LinkButton };

