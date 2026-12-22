"use client";

import { useCallback, useEffect, useRef, useState } from "react";

import { loadAnswerCoachEvaluations } from "./client";
import {
  answerCoachEvaluationKey,
  type AnswerCoachEvaluation,
  type AnswerCoachEvaluations,
} from "./types";

export type AnswerCoachLoadState = "loading" | "ready" | "error";

export function useAnswerCoachEvaluations(): {
  state: AnswerCoachLoadState;
  evaluations: AnswerCoachEvaluations;
  setEvaluation: (evaluation: AnswerCoachEvaluation) => void;
  retry: () => void;
} {
  const [state, setState] = useState<AnswerCoachLoadState>("loading");
  const [evaluations, setEvaluations] = useState<AnswerCoachEvaluations>({});
  const [reloadToken, setReloadToken] = useState(0);
  const epochRef = useRef(0);

  useEffect(() => {
    const epoch = epochRef.current + 1;
    epochRef.current = epoch;
    let active = true;
    loadAnswerCoachEvaluations()
      .then((loaded) => {
        if (!active || epochRef.current !== epoch) return;
        setEvaluations(loaded);
        setState("ready");
      })
      .catch(() => {
        if (!active || epochRef.current !== epoch) return;
        setState("error");
      });

    return () => {
      active = false;
    };
  }, [reloadToken]);

  const retry = useCallback(() => {
    epochRef.current += 1;
    setState("loading");
    setReloadToken((token) => token + 1);
  }, []);

  const setEvaluation = useCallback((evaluation: AnswerCoachEvaluation) => {
    setEvaluations((current) => ({
      ...current,
      [answerCoachEvaluationKey(
        evaluation.source,
        evaluation.profileKey,
        evaluation.sourceItemId,
      )]: evaluation,
    }));
  }, []);

  return { state, evaluations, setEvaluation, retry };
}
