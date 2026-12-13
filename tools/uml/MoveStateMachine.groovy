import com.nomagic.magicdraw.core.Application
import com.nomagic.magicdraw.openapi.uml.SessionManager
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.Package as UmlPackage
import com.nomagic.uml2.ext.magicdraw.statemachines.mdbehaviorstatemachines.StateMachine

// MagicDraw macro: moves the "Monstro fight" state machine (and its diagram) from under MonstroEnemy into a
// package "Busenu diagramos" next to the "patterns" package, so it is easy to find in the Containment tree.
class StateMachineMover {
    static final String FOLDER = 'Busenu diagramos'

    void run(project) {
        def out = { String m -> Application.getInstance().getGUILog().showMessage(m) }
        if (project == null) { out('Open the team project first.'); return }
        def machine = null
        def walk
        walk = { e ->
            if (machine) return
            if (e instanceof StateMachine && e.getName() == 'Monstro fight') { machine = e; return }
            e.getOwnedElement().each { walk(it) }
        }
        walk(project.getPrimaryModel())
        if (!machine) { out('Could not find the "Monstro fight" state machine. Nothing was changed.'); return }
        if (machine.getOwner() instanceof UmlPackage && machine.getOwner().getName() == FOLDER) {
            out("\"Monstro fight\" is already in ${FOLDER}. Nothing was changed."); return
        }

        // MonstroEnemy -> its package (Composite) -> patterns -> the package that holds patterns.
        def boss = machine.getOwner()
        def patterns = boss.getOwner()?.getOwner()
        def target = patterns?.getOwner() instanceof UmlPackage && patterns.getOwner().isEditable() ? patterns.getOwner() : patterns
        if (!(target instanceof UmlPackage) || !target.isEditable() || !machine.isEditable() || !boss.isEditable()) {
            out("Not locked for edit, nothing was changed: ${target?.getHumanName()} / ${boss.getHumanName()}"); return
        }

        def sm = SessionManager.getInstance()
        sm.createSession(project, 'Move Monstro fight to ' + FOLDER)
        try {
            def folder = target.getOwnedElement().find { it instanceof UmlPackage && it.getName() == FOLDER }
            if (folder == null) {
                folder = project.getElementsFactory().createPackageInstance()
                folder.setName(FOLDER)
                folder.setOwner(target)
            }
            if (boss.getClassifierBehavior()?.is(machine)) boss.setClassifierBehavior(null)
            machine.setOwner(folder)
            sm.closeSession(project)
            out("Moved \"Monstro fight\" (with its diagram) to ${folder.getQualifiedName()}. Edit > Undo reverts it.")
        } catch (Throwable t) {
            sm.cancelSession(project)
            out("Failed, nothing was changed: ${t}")
        }
    }
}

new StateMachineMover().run(Application.getInstance().getProject())
