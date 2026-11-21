package com.digimongateway.avisos;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.os.Build;

import androidx.annotation.NonNull;
import androidx.work.Constraints;
import androidx.work.ExistingPeriodicWorkPolicy;
import androidx.work.NetworkType;
import androidx.work.PeriodicWorkRequest;
import androidx.work.WorkManager;
import androidx.work.Worker;
import androidx.work.WorkerParameters;

import com.google.android.gms.tasks.Tasks;
import com.google.firebase.FirebaseApp;
import com.google.firebase.auth.FirebaseAuth;
import com.google.firebase.auth.FirebaseUser;
import com.google.firebase.firestore.DocumentSnapshot;
import com.google.firebase.firestore.FirebaseFirestore;
import com.google.firebase.firestore.QuerySnapshot;

import java.util.HashSet;
import java.util.Set;
import java.util.concurrent.TimeUnit;

/**
 * Avisos com o jogo fechado: a cada ~15 min (o mínimo do Android) o WorkManager acorda este Worker, que usa o login
 * do Firebase já salvo no celular para ler os pedidos de amizade e os convites de raid (publico/{uid}/pedidos e
 * /convites) e mostra uma notificação para cada um ainda não avisado. Sem servidor: o próprio celular consulta.
 * O Unity liga com agendar() (ou desliga com cancelar(), em Settings) e marca como vistos os que já mostrou na tela.
 */
public class AvisoAmigos extends Worker {
    private static final String Trabalho = "aviso_amigos";
    private static final String Canal = "amigos_raids";
    private static final String Prefs = "aviso_amigos";
    private static final String Vistos = "vistos";

    public AvisoAmigos(@NonNull Context context, @NonNull WorkerParameters params) {
        super(context, params);
    }

    /** Liga a verificação periódica (só com internet). Chamar de novo não duplica. */
    public static void agendar(Context c) {
        Constraints regras = new Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build();
        PeriodicWorkRequest pedido = new PeriodicWorkRequest.Builder(AvisoAmigos.class, 15, TimeUnit.MINUTES)
                .setConstraints(regras).build();
        WorkManager.getInstance(c).enqueueUniquePeriodicWork(Trabalho, ExistingPeriodicWorkPolicy.KEEP, pedido);
    }

    public static void cancelar(Context c) {
        WorkManager.getInstance(c).cancelUniqueWork(Trabalho);
    }

    /** O jogo já mostrou este pedido/convite: não precisa notificar depois. */
    public static synchronized void marcarVisto(Context c, String id) {
        SharedPreferences sp = c.getSharedPreferences(Prefs, Context.MODE_PRIVATE);
        Set<String> vistos = new HashSet<>(sp.getStringSet(Vistos, new HashSet<String>()));
        if (vistos.add(id)) sp.edit().putStringSet(Vistos, vistos).apply();
    }

    @NonNull
    @Override
    public Result doWork() {
        Context c = getApplicationContext();
        try {
            if (FirebaseApp.getApps(c).isEmpty()) FirebaseApp.initializeApp(c);
            FirebaseUser usuario = FirebaseAuth.getInstance().getCurrentUser();
            if (usuario == null) return Result.success(); // não entrou com o Google: nada a verificar
            FirebaseFirestore banco = FirebaseFirestore.getInstance();
            String uid = usuario.getUid();

            SharedPreferences sp = c.getSharedPreferences(Prefs, Context.MODE_PRIVATE);
            Set<String> vistos = new HashSet<>(sp.getStringSet(Vistos, new HashSet<String>()));
            boolean mudou = false;

            QuerySnapshot pedidos = Tasks.await(banco.collection("publico").document(uid).collection("pedidos").get(), 30, TimeUnit.SECONDS);
            for (DocumentSnapshot d : pedidos.getDocuments()) {
                if (!vistos.add("pedido_" + d.getId())) continue;
                mudou = true;
                String nome = d.getString("nome");
                notificar(c, ("pedido_" + d.getId()).hashCode(), "Friend request",
                        (nome != null && !nome.isEmpty() ? nome : "A Tamer") + " wants to be your friend!");
            }

            long agora = System.currentTimeMillis() / 1000L;
            QuerySnapshot convites = Tasks.await(banco.collection("publico").document(uid).collection("convites").get(), 30, TimeUnit.SECONDS);
            for (DocumentSnapshot d : convites.getDocuments()) {
                Long fim = d.getLong("fim");
                if (fim != null && fim <= agora) continue; // raid já acabou
                if (!vistos.add("raid_" + d.getId())) continue;
                mudou = true;
                String de = d.getString("de");
                String especie = d.getString("especie");
                Long estrelas = d.getLong("estrelas");
                notificar(c, ("raid_" + d.getId()).hashCode(), "Raid invite",
                        (de != null && !de.isEmpty() ? de : "A friend") + " invited you to a "
                                + (estrelas != null ? estrelas + "★ " : "") + (especie != null ? especie + " " : "") + "raid!");
            }

            if (mudou) sp.edit().putStringSet(Vistos, vistos).apply();
        } catch (Exception e) {
            // Sem internet, sem permissão ou login vencido: tenta de novo na próxima vez.
        }
        return Result.success();
    }

    private static void notificar(Context c, int id, String titulo, String texto) {
        NotificationManager nm = (NotificationManager) c.getSystemService(Context.NOTIFICATION_SERVICE);
        if (nm == null) return;
        Notification.Builder b;
        if (Build.VERSION.SDK_INT >= 26) {
            if (nm.getNotificationChannel(Canal) == null)
                nm.createNotificationChannel(new NotificationChannel(Canal, "Friends & raids", NotificationManager.IMPORTANCE_DEFAULT));
            b = new Notification.Builder(c, Canal);
        } else {
            b = new Notification.Builder(c);
        }
        Intent abrir = c.getPackageManager().getLaunchIntentForPackage(c.getPackageName());
        if (abrir != null) {
            abrir.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_RESET_TASK_IF_NEEDED);
            b.setContentIntent(PendingIntent.getActivity(c, id, abrir, PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE));
        }
        int icone = c.getResources().getIdentifier("icon_0", "drawable", c.getPackageName()); // ícone das notificações do Unity
        if (icone == 0) icone = c.getApplicationInfo().icon;
        b.setSmallIcon(icone).setContentTitle(titulo).setContentText(texto).setAutoCancel(true);
        try {
            nm.notify(id, b.build());
        } catch (SecurityException e) {
            // Android 13+: o jogador não deu permissão de notificações.
        }
    }
}
