package main

import (
	"path/filepath"
	"testing"
	"time"
)

func TestSyncStateRoundTrip(t *testing.T) {
	path := filepath.Join(t.TempDir(), "nested", "sync_state.json")
	expected := syncState{
		LastSuccessfulSync:        time.Date(2026, 10, 16, 12, 30, 0, 0, time.UTC),
		LastProcessedInternalDate: 1760617800000,
	}

	if err := saveSyncState(path, expected); err != nil {
		t.Fatalf("saveSyncState() error = %v", err)
	}
	actual, err := loadSyncState(path)
	if err != nil {
		t.Fatalf("loadSyncState() error = %v", err)
	}
	if !actual.LastSuccessfulSync.Equal(expected.LastSuccessfulSync) {
		t.Fatalf("LastSuccessfulSync = %v, want %v", actual.LastSuccessfulSync, expected.LastSuccessfulSync)
	}
	if actual.LastProcessedInternalDate != expected.LastProcessedInternalDate {
		t.Fatalf("LastProcessedInternalDate = %v, want %v", actual.LastProcessedInternalDate, expected.LastProcessedInternalDate)
	}
}

func TestLoadSyncStateReturnsEmptyForMissingFile(t *testing.T) {
	state, err := loadSyncState(filepath.Join(t.TempDir(), "missing.json"))
	if err != nil {
		t.Fatalf("loadSyncState() error = %v", err)
	}
	if !state.LastSuccessfulSync.IsZero() || state.LastProcessedInternalDate != 0 {
		t.Fatalf("state = %+v, want zero", state)
	}
}
