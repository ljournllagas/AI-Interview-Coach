import { NewJobDescriptionForm } from "@/components/documents/new-job-description-form";

export default function NewJobDescriptionPage() {
  return (
    <div className="flex flex-col gap-6">
      <h1 className="font-heading text-2xl font-semibold text-text-primary">
        New job description
      </h1>
      <NewJobDescriptionForm />
    </div>
  );
}
