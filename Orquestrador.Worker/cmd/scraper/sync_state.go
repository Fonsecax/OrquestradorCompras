package main

import (
	"encoding/json"
	"os"
	"path/filepath"
	"time"
)

type syncState struct {
	LastSuccessfulSync time.Time `json:"lastSuccessfulSync"`
	// LastProcessedInternalDate guarda o internalDate (ms) da mensagem mais recente
	// já tratada. A consulta do Gmail tem granularidade de dia; este cursor evita
	// reprocessar mensagens antigas e também não pula mensagens do mesmo dia.
	LastProcessedInternalDate int64 `json:"lastProcessedInternalDate,omitempty"`
}

func loadSyncState(path string) (syncState, error) {
	data, err := os.ReadFile(path)
	if err != nil {
		if os.IsNotExist(err) {
			return syncState{}, nil
		}
		return syncState{}, err
	}
	var state syncState
	if err := json.Unmarshal(data, &state); err != nil {
		return syncState{}, err
	}
	return state, nil
}

func saveSyncState(path string, state syncState) error {
	if err := os.MkdirAll(filepath.Dir(path), 0700); err != nil {
		return err
	}
	data, err := json.MarshalIndent(state, "", "  ")
	if err != nil {
		return err
	}
	temporary := path + ".tmp"
	if err := os.WriteFile(temporary, data, 0600); err != nil {
		return err
	}
	return os.Rename(temporary, path)
}
