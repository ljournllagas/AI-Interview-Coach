export type CodingCertificateFacts = {
  trackName: string;
  languages: string[];
  total: number;
  ownPassed: number;
  firstPassAt: string;
  lastPassAt: string;
};

export type KnowledgeCheckCertificateFacts = {
  profileName: string;
  questionCount: number;
  correctCount: number;
  passedAt: string;
};

type CertificateBase = {
  id: string;
  careerProfileKey: string;
  holderName: string;
  code: string;
  issuedAt: string;
};

export type CertificateView = CertificateBase &
  (
    | { kind: "coding_track"; facts: CodingCertificateFacts }
    | { kind: "knowledge_check"; facts: KnowledgeCheckCertificateFacts }
  );

export type TrackState = "none" | "in_progress" | "earned" | "created" | "not_possible";

export type CodingTrackView = {
  careerProfileKey: string;
  trackName: string;
  state: TrackState;
  total: number;
  passedKeys: string[];
  ownPassed: number;
  ownNeeded: number;
  openedBeforePass: string[];
  nextChallengeKey: string | null;
};

export type CertificateListView = {
  enabled: boolean;
  certificates: CertificateView[];
  track: CodingTrackView | null;
  closedByDataDeletion: string[];
};
