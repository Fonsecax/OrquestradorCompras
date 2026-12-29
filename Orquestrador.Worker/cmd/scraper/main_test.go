package main

import "testing"

func TestExtractAuthCode(t *testing.T) {
	cases := []struct {
		name  string
		input string
		want  string
	}{
		{"raw code", "4/0Aabc_def-123\n", "4/0Aabc_def-123"},
		{"full redirect url", "http://localhost/?code=4%2F0Aabc_def-123&scope=email\n", "4/0Aabc_def-123"},
		{"code prefix", "code=4/0Aabc_def-123", "4/0Aabc_def-123"},
		{"percent encoded code", "4%2F0Aabc_def-123", "4/0Aabc_def-123"},
	}
	for _, test := range cases {
		got, err := extractAuthCode(test.input)
		if err != nil {
			t.Errorf("%s: extractAuthCode() error = %v", test.name, err)
			continue
		}
		if got != test.want {
			t.Errorf("%s: got %q, want %q", test.name, got, test.want)
		}
	}
}

func TestExtractAuthCodeRejectsErrors(t *testing.T) {
	if _, err := extractAuthCode("http://localhost/?error=access_denied"); err == nil {
		t.Fatal("expected error for access_denied")
	}
	if _, err := extractAuthCode("   "); err == nil {
		t.Fatal("expected error for empty input")
	}
	if _, err := extractAuthCode("http://localhost/?scope=x"); err == nil {
		t.Fatal("expected error when code is missing")
	}
}
