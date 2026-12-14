import { Button as ButtonPrimitive } from "@base-ui/react/button";
import { cva, type VariantProps } from "class-variance-authority";
import { cn } from "cn";
import Link from "next/link";
import type { ComponentProps } from "react";

const buttonVariants = cva(
  "group/button inline-flex shrink-0 items-center justify-center gap-2 rounded-[var(--radius-control)] border border-transparent bg-clip-padding text-sm font-medium whitespace-nowrap transition-colors outline-none select-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background disabled:pointer-events-none disabled:opacity-50 aria-invalid:border-destructive [&_svg]:pointer-events-none [&_svg]:shrink-0 [&_svg:not([class*='size-'])]:size-4",
  {
    variants: {
      variant: {
        default: "bg-primary text-primary-foreground shadow-[inset_0_1px_0_rgba(255,255,255,0.16)] hover:bg-primary-hover active:bg-primary-pressed disabled:bg-[var(--palette-neutral-200)] disabled:text-[var(--palette-neutral-600)] disabled:opacity-100 dark:bg-primary dark:[background-image:linear-gradient(100deg,var(--palette-mint-400),var(--palette-cyan-400))] dark:text-[var(--palette-neutral-950)] dark:hover:brightness-110 dark:disabled:bg-[var(--palette-neutral-800)] dark:disabled:bg-none dark:disabled:text-[var(--palette-neutral-400)]",
        outline:
          "border-border-control bg-surface text-text-primary hover:border-signal/50 hover:bg-primary-subtle hover:text-text-primary",
        secondary: "bg-surface text-text-primary border-border-control hover:bg-primary-subtle",
        ghost: "text-text-secondary hover:bg-primary-subtle hover:text-text-primary",
        destructive:
          "bg-danger text-white hover:bg-danger/90 disabled:bg-[var(--palette-neutral-200)] disabled:text-[var(--palette-neutral-600)] disabled:opacity-100 dark:text-[var(--palette-neutral-950)] dark:disabled:bg-[var(--palette-neutral-800)] dark:disabled:text-[var(--palette-neutral-400)]",
        link: "text-primary underline-offset-4 hover:underline",
      },
      size: {
        default: "h-11 px-4",
        sm: "h-10 px-3 text-sm",
        lg: "h-11 px-5 text-base",
        icon: "size-11",
        "icon-xs": "size-9",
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

