"use client";

import * as React from "react";
import { Popover as PopoverPrimitive } from "@base-ui/react/popover";
import { cn } from "cn";

function Popover({ ...props }: PopoverPrimitive.Root.Props) {
  return <PopoverPrimitive.Root data-slot="popover" {...props} />;
}

function PopoverTrigger({
  ref,
  className,
  ...props
}: PopoverPrimitive.Trigger.Props & React.RefAttributes<HTMLElement>) {
  return (
    <PopoverPrimitive.Trigger
      ref={ref}
      data-slot="popover-trigger"
      className={className}
      {...props}
    />
  );
}

function PopoverPortal({ ...props }: PopoverPrimitive.Portal.Props) {
  return <PopoverPrimitive.Portal data-slot="popover-portal" {...props} />;
}

function PopoverPositioner({
  className,
  ...props
}: PopoverPrimitive.Positioner.Props & React.RefAttributes<HTMLDivElement>) {
  return (
    <PopoverPrimitive.Positioner
      data-slot="popover-positioner"
      className={cn("z-50 outline-none", className)}
      {...props}
    />
  );
}

function PopoverPopup({
  ref,
  className,
  ...props
}: PopoverPrimitive.Popup.Props & React.RefAttributes<HTMLDivElement>) {
  return (
    <PopoverPrimitive.Popup
      ref={ref}
      data-slot="popover-content"
      className={cn(
        "z-50 w-80 max-w-[calc(100vw-2rem)] rounded-card border border-border bg-popover p-4 text-sm text-text-primary shadow-[var(--shadow-low)] outline-none print:hidden",
        className,
      )}
      {...props}
    />
  );
}

function PopoverClose({ ...props }: PopoverPrimitive.Close.Props) {
  return <PopoverPrimitive.Close data-slot="popover-close" {...props} />;
}

export { Popover, PopoverClose, PopoverPopup, PopoverPortal, PopoverPositioner, PopoverTrigger };
