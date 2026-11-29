-- A process with a sensitivity list is its body followed by `wait on` its list (LRM 11.3).
library ieee;
use ieee.std_logic_1164.all;

entity exec_equiv is
  port (a, b : in std_logic; y1, y2 : out std_logic);
end entity;

architecture sim of exec_equiv is
begin
  p1 : process (a, b)
  begin
    y1 <= a xor b;
  end process;

  p2 : process
  begin
    y2 <= a xor b;
    wait on a, b;
  end process;
end architecture;
