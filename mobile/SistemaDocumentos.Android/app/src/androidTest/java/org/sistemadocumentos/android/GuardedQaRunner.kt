package org.sistemadocumentos.android

import android.app.Application
import android.content.Context
import androidx.test.runner.AndroidJUnitRunner
import org.sistemadocumentos.android.qa.QaIsolationGate

class GuardedQaRunner : AndroidJUnitRunner() {
    override fun newApplication(cl: ClassLoader, className: String, context: Context): Application {
        // Earlier than Application.onCreate / ViewModel restoration / ActivityScenario rules.
        // Even fixture bootstrap is blocked: an existing app might have a protected session saved.
        try {
            QaIsolationGate.verifyLocalProofBeforeApplication(context, org.sistemadocumentos.android.qa.QaTrustPin.SHA256)
        } catch (failure: Throwable) {
            android.util.Log.e("SistemaDocsQaGate", "QA attestation rejected before Application creation", failure)
            throw failure
        }
        return super.newApplication(cl, className, context)
    }

    override fun onStart() {
        // No test, ActivityScenario rule or fixture can run until private-CA HTTPS readiness passes.
        QaIsolationGate.verifyReadinessAndApprove()
        super.onStart()
    }
}
