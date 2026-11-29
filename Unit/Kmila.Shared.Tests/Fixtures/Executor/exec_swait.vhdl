library ieee;
use ieee.std_logic_1164.all;

entity exec_swait is
  port (a : in std_logic; y : out std_logic);
end entity;

architecture sim of exec_swait is
  procedure pause is
  begin
    wait for 1 ns;
  end procedure;
begin
  process (a)
  begin
    pause;
    y <= a;
  end process;
end architecture;
