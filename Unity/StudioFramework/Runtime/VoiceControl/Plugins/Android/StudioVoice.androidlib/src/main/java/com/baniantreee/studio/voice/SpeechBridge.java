package com.baniantreee.studio.voice;

import android.app.Activity;
import android.content.Intent;
import android.os.Build;
import android.os.Bundle;
import android.speech.RecognitionListener;
import android.speech.RecognizerIntent;
import android.speech.SpeechRecognizer;

import java.util.ArrayList;

/**
 * Thin wrapper over android.speech.SpeechRecognizer for Unity. All recogniser calls run on the UI thread,
 * as Android requires. Results are passed to a C# AndroidJavaProxy implementing {@link Listener}; the C# side
 * marshals them back to Unity's main thread. No audio is stored.
 */
public final class SpeechBridge {

    public interface Listener {
        void onResults(String[] texts, float[] confidences, boolean isFinal);
        void onError(int code);
        void onListening(boolean listening);
    }

    private final Activity activity;
    private final Listener listener;
    private SpeechRecognizer recognizer;
    private boolean onDevice;
    private boolean continuous;
    private boolean active;
    private String language = "en";
    private boolean preferOnDevice = true;

    public SpeechBridge(Activity activity, Listener listener) {
        this.activity = activity;
        this.listener = listener;
    }

    public static boolean isAvailable(Activity activity) {
        if (Build.VERSION.SDK_INT >= 31 && SpeechRecognizer.isOnDeviceRecognitionAvailable(activity)) return true;
        return SpeechRecognizer.isRecognitionAvailable(activity);
    }

    public static boolean isOnDeviceAvailable(Activity activity) {
        return Build.VERSION.SDK_INT >= 31 && SpeechRecognizer.isOnDeviceRecognitionAvailable(activity);
    }

    /** True when the last session used the on-device recogniser (audio stays on the phone). */
    public boolean usesOnDevice() {
        return onDevice;
    }

    public void start(final String lang, final boolean preferOffline, final boolean keepListening) {
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                language = lang;
                preferOnDevice = preferOffline;
                continuous = keepListening;
                active = true;
                ensureRecognizer();
                listen();
            }
        });
    }

    public void stop() {
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                active = false;
                continuous = false;
                if (recognizer != null) {
                    recognizer.cancel();
                    recognizer.destroy();
                    recognizer = null;
                }
                listener.onListening(false);
            }
        });
    }

    private void ensureRecognizer() {
        if (recognizer != null) return;
        onDevice = preferOnDevice && isOnDeviceAvailable(activity);
        recognizer = onDevice && Build.VERSION.SDK_INT >= 31
                ? SpeechRecognizer.createOnDeviceSpeechRecognizer(activity)
                : SpeechRecognizer.createSpeechRecognizer(activity);
        recognizer.setRecognitionListener(new RecognitionListener() {
            @Override public void onReadyForSpeech(Bundle params) { listener.onListening(true); }
            @Override public void onBeginningOfSpeech() { }
            @Override public void onRmsChanged(float rmsdB) { }
            @Override public void onBufferReceived(byte[] buffer) { }
            @Override public void onEndOfSpeech() { }
            @Override public void onEvent(int eventType, Bundle params) { }

            @Override public void onPartialResults(Bundle partial) { deliver(partial, false); }

            @Override public void onResults(Bundle results) {
                deliver(results, true);
                restartIfContinuous();
            }

            @Override public void onError(int error) {
                listener.onError(error);
                boolean fatal = error == SpeechRecognizer.ERROR_INSUFFICIENT_PERMISSIONS
                        || error == SpeechRecognizer.ERROR_CLIENT;
                if (fatal) { active = false; listener.onListening(false); return; }
                restartIfContinuous();
            }
        });
    }

    private void listen() {
        if (!active || recognizer == null) return;
        Intent intent = new Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH);
        intent.putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL, RecognizerIntent.LANGUAGE_MODEL_FREE_FORM);
        intent.putExtra(RecognizerIntent.EXTRA_LANGUAGE, language);
        intent.putExtra(RecognizerIntent.EXTRA_PARTIAL_RESULTS, true);
        intent.putExtra(RecognizerIntent.EXTRA_MAX_RESULTS, 5);
        intent.putExtra(RecognizerIntent.EXTRA_PREFER_OFFLINE, preferOnDevice);
        recognizer.startListening(intent);
    }

    private void restartIfContinuous() {
        if (active && continuous) listen();
        else { active = false; listener.onListening(false); }
    }

    private void deliver(Bundle bundle, boolean isFinal) {
        if (bundle == null) return;
        ArrayList<String> texts = bundle.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION);
        if (texts == null || texts.isEmpty()) return;
        float[] scores = bundle.getFloatArray(SpeechRecognizer.CONFIDENCE_SCORES);
        float[] confidences = new float[texts.size()];
        for (int i = 0; i < confidences.length; i++) {
            // Recognisers that report no score (or -1) get a neutral 0.8; the phrase match still has to be strong.
            float s = scores != null && i < scores.length ? scores[i] : -1f;
            confidences[i] = s >= 0f ? s : 0.8f;
        }
        listener.onResults(texts.toArray(new String[0]), confidences, isFinal);
    }
}
