export type CodingCertificateFacts = {
  trackName: string;
  languages: string[];
  total: number;
  ownPassed: number;
  firstPassAt: string;
  lastPassAt: string;
};

export type CertificateView = {
  id: string;
  kind: string;
  careerProfileKey: string;
  holderName: string;
  code: string;
  issuedAt: string;
  facts: CodingCertificateFacts;
};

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
