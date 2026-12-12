-- Contraejemplo: FSM cuyo registro de estado ES el puerto de salida 'state' (std_logic_vector con constantes, no tipo enumerado); yosys no extrae una FSM que maneja un puerto, asi que no debe recodificarse a one-hot.
library ieee;
use ieee.std_logic_1164.all;

entity fo_state_port is
  port (
    clk   : in  std_logic;
    rst   : in  std_logic;
    go    : in  std_logic;
    hold  : in  std_logic;
    stop  : in  std_logic;
    state : out std_logic_vector(2 downto 0);
    busy  : out std_logic
  );
end entity fo_state_port;

architecture rtl of fo_state_port is
  constant IDLE  : std_logic_vector(2 downto 0) := "000";
  constant RUN   : std_logic_vector(2 downto 0) := "001";
  constant PAUSE : std_logic_vector(2 downto 0) := "010";
  constant DONE  : std_logic_vector(2 downto 0) := "100";
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if rst = '1' then
        state <= IDLE;
      else
        case state is
          when IDLE =>
            if go = '1' then state <= RUN; end if;
          when RUN =>
            if stop = '1' then state <= DONE; elsif hold = '1' then state <= PAUSE; end if;
          when PAUSE =>
            if stop = '1' then state <= DONE; elsif hold = '0' then state <= RUN; end if;
          when DONE =>
            state <= IDLE;
          when others =>
            state <= IDLE;
        end case;
      end if;
    end if;
  end process;

  busy <= '1' when state = RUN or state = PAUSE else '0';
end architecture rtl;
